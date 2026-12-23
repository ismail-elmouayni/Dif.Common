using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The tenant AI policy for its administrator: the enable switch, the providers allowed, the external MCP permission, the rights (two choices per
/// family and level pair: allowed, and with a confirmation), suspend and resume, and the action log with its filters, its paging and the names of
/// the members. Always-confirmed levels cannot be allowed without a confirmation. The form is compared with the saved policy: suspend and resume act
/// at once and keep it, and a save sends it whole. After a version conflict nothing can be saved until the policy is read again.
/// </summary>
public sealed class AiPolicyViewModel : AiViewModelBase
{
    /// <summary>The page size of the action log.</summary>
    public const int AuditPageSize = 20;

    private const string _forbidden = "Forbidden";
    private const string _requireConfirmation = "RequireConfirmation";
    private const string _allowed = "Allowed";

    private readonly IAiHarnessClient _client;
    private readonly Func<Guid, CancellationToken, Task<IReadOnlyDictionary<Guid, string>>>? _listMemberNames;
    private readonly Dictionary<(string Family, string Level), bool> _confirmationChoices = [];
    private Guid? _tenantId;
    private AiPolicyResponse? _policy;
    private AiPagedResponse<AiActionAuditResponse>? _audit;
    private IReadOnlyDictionary<Guid, string>? _memberNames;
    private List<AiPolicyRuleDto> _rules = [];
    private List<string> _providers = [];
    private bool _enabled;
    private bool _allowMcp;
    private string? _auditMode;
    private bool _auditFindingsOnly;
    private int _auditPage = 1;
    private int _auditRequest;
    private string _saved = string.Empty;

    /// <param name="client">The harness client.</param>
    /// <param name="texts">The texts.</param>
    /// <param name="listMemberNames">
    /// The display names of the members of a tenant, by user identifier, as the host knows them. Optional: without it, or when it fails, the log shows
    /// the start of the identifier.
    /// </param>
    public AiPolicyViewModel(
        IAiHarnessClient client,
        IAiTexts texts,
        Func<Guid, CancellationToken, Task<IReadOnlyDictionary<Guid, string>>>? listMemberNames = null)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _listMemberNames = listMemberNames;
    }

    public Guid? TenantId => _tenantId;

    public bool Loading { get; private set; }

    /// <summary>True when the caller is not the administrator of the tenant: the view shows the forbidden state.</summary>
    public bool Forbidden { get; private set; }

    public string? LoadError { get; private set; }

    /// <summary>True while the policy is saved, suspended, resumed or read again. The form stays editable.</summary>
    public bool Busy { get; private set; }

    /// <summary>The result of the last change, or the reason a suspend or resume failed: the text and whether it is an error.</summary>
    public (string Text, bool IsError)? Message { get; private set; }

    /// <summary>Why the last save did not go through, or null. The changes are still in the form.</summary>
    public string? SaveError { get; private set; }

    /// <summary>
    /// True once a save was refused because the policy changed in the meantime. Only a successful <see cref="ReloadAsync"/> ends it: until then a save
    /// would overwrite what the other administrator did.
    /// </summary>
    public bool HasConflict { get; private set; }

    /// <summary>Why the last reload did not go through, or null. The conflict, and its message, stay.</summary>
    public string? ReloadError { get; private set; }

    /// <summary>True when there is something to settle: unsaved changes, or a conflict, even without any change left in the form.</summary>
    public bool NeedsAction => IsDirty || HasConflict;

    /// <summary>The state of the assistant, from the saved policy: the unsaved changes do not count.</summary>
    public AiAssistantState AssistantState => _policy switch
    {
        { SuspendedAt: not null } => AiAssistantState.Suspended,
        { Enabled: true } => AiAssistantState.Active,
        _ => AiAssistantState.Disabled,
    };

    /// <summary>Changes each time the server gives the policy: what depends on it must then be read again.</summary>
    public int Revision { get; private set; }

    public DateTimeOffset? SuspendedAt => _policy?.SuspendedAt;

    public bool IsSuspended => _policy?.SuspendedAt is not null;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            Edited();
        }
    }

    public bool AllowExternalMcp
    {
        get => _allowMcp;
        set
        {
            _allowMcp = value;
            Edited();
        }
    }

    public IReadOnlyList<string> AllowedProviders => _providers;

    /// <summary>The providers the platform offers; one row each, allowed or not.</summary>
    public IReadOnlyList<AiProviderOnboardingResponse> OfferedProviders { get; private set; } = [];

    public string? ProvidersError { get; private set; }

    public IReadOnlyList<AiPolicyRuleDto> Rules => _rules;

    /// <summary>The rights by group, in the order of the server. A group without any right is left out.</summary>
    public IReadOnlyList<AiRightGroup> RightGroups => Enum.GetValues<AiRightGroupKind>()
        .Select(kind => new AiRightGroup(kind, _rules.Where(rule => GroupOf(rule.Level) == kind).ToList()))
        .Where(group => group.Rules.Count > 0)
        .ToList();

    /// <summary>True when the form differs from the saved policy.</summary>
    public bool IsDirty => Snapshot() != _saved;

    public IReadOnlyList<AiActionAuditResponse> AuditRows => _audit?.Items ?? [];

    public int AuditPage => _auditPage;

    public int AuditTotal => _audit?.TotalCount ?? 0;

    public int AuditPageCount => PageCountOf(_audit);

    public bool AuditLoading { get; private set; }

    public string? AuditError { get; private set; }

    /// <summary>The mode filter of the log: null for all modes, or <see cref="AiNames.AccessModes"/>.</summary>
    public string? AuditMode => _auditMode;

    /// <summary>True to keep only the actions with a review finding.</summary>
    public bool AuditFindingsOnly => _auditFindingsOnly;

    /// <summary>True when the log is filtered: an empty answer does not mean an empty log.</summary>
    public bool HasAuditFilter => _auditMode is not null || _auditFindingsOnly;

    /// <summary>The effect levels that always need a human confirmation: they can never be allowed without one.</summary>
    public static bool IsAlwaysConfirmed(string level) => level is "Validate" or "Transmit";

    /// <summary>Whether a decision may be set on a right: an always-confirmed level cannot be allowed without a confirmation.</summary>
    public static bool CanSetDecision(string level, string decision) => !(decision == _allowed && IsAlwaysConfirmed(level));

    /// <summary>The decision of a family and level; none is forbidden.</summary>
    public string DecisionOf(string family, string level) =>
        _rules.FirstOrDefault(rule => rule.Family == family && rule.Level == level)?.Decision ?? _forbidden;

    /// <summary>Whether the assistant may do it, with or without a confirmation.</summary>
    public bool IsAllowed(string family, string level) => DecisionOf(family, level) != _forbidden;

    /// <summary>Whether the assistant asks the member first.</summary>
    public bool NeedsConfirmation(string family, string level) => DecisionOf(family, level) == _requireConfirmation;

    /// <summary>Whether the confirmation is a choice: the right is allowed, and its level is not always confirmed.</summary>
    public bool CanChooseConfirmation(string family, string level) => IsAllowed(family, level) && !IsAlwaysConfirmed(level);

    /// <summary>
    /// Allows or forbids a right. Allowed again, it takes back the confirmation it had; the first time, reading needs none and the rest asks for one.
    /// </summary>
    public void SetAllowed(string family, string level, bool allowed)
    {
        if (allowed == IsAllowed(family, level))
        {
            return;
        }

        if (!allowed)
        {
            _confirmationChoices[(family, level)] = NeedsConfirmation(family, level);
            SetDecision(family, level, _forbidden);
            return;
        }

        var confirm = IsAlwaysConfirmed(level)
            || (_confirmationChoices.TryGetValue((family, level), out var choice) ? choice : level != "Read");
        SetDecision(family, level, confirm ? _requireConfirmation : _allowed);
    }

    /// <summary>Asks for a confirmation or not. Without effect on a forbidden right or on an always-confirmed level.</summary>
    public void SetConfirmation(string family, string level, bool confirm)
    {
        if (CanChooseConfirmation(family, level))
        {
            SetDecision(family, level, confirm ? _requireConfirmation : _allowed);
        }
    }

    /// <summary>Sets the decision of one right. A refused change (an always-confirmed level allowed) leaves it as it was.</summary>
    public void SetDecision(string family, string level, string decision)
    {
        var index = _rules.FindIndex(rule => rule.Family == family && rule.Level == level);
        if (index >= 0 && CanSetDecision(level, decision))
        {
            _rules[index] = _rules[index] with { Decision = decision };
            Edited();
        }
    }

    public void ToggleProvider(string provider, bool allowed)
    {
        _providers.RemoveAll(item => item == provider);
        if (allowed)
        {
            _providers.Add(provider);
        }

        Edited();
    }

    /// <summary>Reads the policy of the tenant. The log and the providers have their own load: a failure of one leaves the rest usable.</summary>
    public async Task LoadAsync(Guid tenantId, CancellationToken ct = default)
    {
        _tenantId = tenantId;
        Loading = true;
        LoadError = null;
        Forbidden = false;
        Refresh();
        try
        {
            var result = await _client.GetPolicyAsync(tenantId, ct);
            if (result.IsForbidden)
            {
                Forbidden = true;
            }
            else if (result.IsSuccess && result.Value is { } policy)
            {
                Accept(policy, keepForm: false);
            }
            else
            {
                LoadError = Failure(result, "policy.unavailable", "policy.loadError");
            }
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    /// <summary>Reads the providers the platform offers.</summary>
    public async Task LoadProvidersAsync(CancellationToken ct = default)
    {
        var result = await _client.ListProvidersAsync(ct);
        OfferedProviders = result.IsSuccess ? result.Value ?? [] : [];
        ProvidersError = result.IsSuccess ? null : Failure(result, "common.unavailable", "common.unavailable");
        Refresh();
    }

    /// <summary>
    /// Saves the form as the tenant policy: every right and every allowed provider, shown or not. What the owner changed while the save ran is kept as
    /// unsaved. On a refusal the changes stay in the form. Refused after a conflict, until the policy is read again.
    /// </summary>
    public async Task SaveAsync(CancellationToken ct = default)
    {
        if (Busy || HasConflict || _tenantId is not { } tenant)
        {
            return;
        }

        SaveError = null;
        Start();
        var sent = Snapshot();
        try
        {
            var result = await _client.UpdatePolicyAsync(tenant, new UpdateAiPolicyRequest(_enabled, _providers.ToList(), _rules.ToList(), _allowMcp), ct);
            if (result.IsSuccess && result.Value is { } policy)
            {
                Accept(policy, keepForm: Snapshot() != sent);
                Message = (Text("policy.saved"), false);
            }
            else
            {
                HasConflict = result.IsConflict;
                SaveError = result.IsConflict ? Text("policy.save.conflict") : Failure(result, "policy.save.unavailable", "policy.saveError");
            }
        }
        finally
        {
            Stop();
        }
    }

    /// <summary>Drops the changes: the form takes its saved values back, without a call. After a conflict these are outdated, so the policy is read again.</summary>
    public Task CancelAsync(CancellationToken ct = default)
    {
        if (HasConflict)
        {
            return ReloadAsync(ct);
        }

        if (!Busy && _policy is { } policy)
        {
            Message = null;
            SaveError = null;
            Fill(policy);
            Refresh();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Reads the policy again after a conflict and drops the local changes. The log keeps its filters and its page. On a failure the conflict and the
    /// changes stay.
    /// </summary>
    public async Task ReloadAsync(CancellationToken ct = default)
    {
        if (Busy || _tenantId is not { } tenant)
        {
            return;
        }

        ReloadError = null;
        Start();
        try
        {
            var result = await _client.GetPolicyAsync(tenant, ct);
            if (result.IsSuccess && result.Value is { } policy)
            {
                HasConflict = false;
                SaveError = null;
                Accept(policy, keepForm: false);
                Message = (Text("policy.reloaded"), false);
            }
            else if (result.IsForbidden)
            {
                Forbidden = true;
            }
            else
            {
                ReloadError = Failure(result, "policy.unavailable", "policy.loadError");
            }
        }
        finally
        {
            Stop();
        }
    }

    /// <summary>Suspends the assistant at once. Without effect when it already is: a repeated click is harmless.</summary>
    public Task SuspendAsync(CancellationToken ct = default) => ChangeStateAsync(suspend: true, ct);

    /// <summary>Resumes the assistant at once. Without effect when it is not suspended.</summary>
    public Task ResumeAsync(CancellationToken ct = default) => ChangeStateAsync(suspend: false, ct);

    /// <summary>Clears the result of the last change (the owner moved on). An error stays until the next try.</summary>
    public void ClearMessage()
    {
        if (Message is { IsError: false })
        {
            Message = null;
            Refresh();
        }
    }

    /// <summary>Reads the current page of the action log, and the names of the members the first time.</summary>
    public Task LoadAuditAsync(CancellationToken ct = default) => Task.WhenAll(ReadMemberNamesAsync(ct), ReadAuditAsync(ct));

    public async Task ChangeAuditPageAsync(int page, CancellationToken ct = default)
    {
        _auditPage = page;
        await LoadAuditAsync(ct);
    }

    /// <summary>The mode filter of the log. A change starts again from the first page.</summary>
    public async Task SetAuditModeAsync(string? mode, CancellationToken ct = default)
    {
        _auditMode = string.IsNullOrEmpty(mode) ? null : mode;
        _auditPage = 1;
        await LoadAuditAsync(ct);
    }

    /// <summary>The findings filter of the log. It combines with the mode filter.</summary>
    public async Task SetAuditFindingsOnlyAsync(bool findingsOnly, CancellationToken ct = default)
    {
        _auditFindingsOnly = findingsOnly;
        _auditPage = 1;
        await LoadAuditAsync(ct);
    }

    /// <summary>Removes the filters of the log and reads its first page.</summary>
    public async Task ClearAuditFiltersAsync(CancellationToken ct = default)
    {
        _auditMode = null;
        _auditFindingsOnly = false;
        _auditPage = 1;
        await LoadAuditAsync(ct);
    }

    /// <summary>The display name of a member, or the start of the identifier when the host does not know it (a former member, for example).</summary>
    public string MemberName(Guid userId) =>
        _memberNames is not null && _memberNames.TryGetValue(userId, out var name) && !string.IsNullOrWhiteSpace(name) ? name : userId.ToString()[..8];

    private static int PageCountOf(AiPagedResponse<AiActionAuditResponse>? log) =>
        Math.Max(1, (int)Math.Ceiling((log?.TotalCount ?? 0) / (double)AuditPageSize));

    private static AiRightGroupKind? GroupOf(string level) => level switch
    {
        "Read" => AiRightGroupKind.Consult,
        "Notify" or "Propose" or "Prepare" => AiRightGroupKind.Prepare,
        "Validate" or "Transmit" => AiRightGroupKind.Validate,
        _ => null,
    };

    private static string Snapshot(bool enabled, bool allowMcp, IEnumerable<string> allowedProviders, IEnumerable<AiPolicyRuleDto> policyRules)
    {
        var providers = string.Join(',', allowedProviders.OrderBy(provider => provider, StringComparer.Ordinal));
        var rules = string.Join(';', policyRules.Select(rule => $"{rule.Family}/{rule.Level}={rule.Decision}"));
        return $"{enabled}|{allowMcp}|{providers}|{rules}";
    }

    private string Snapshot() => Snapshot(_enabled, _allowMcp, _providers, _rules);

    /// <summary>Gives the form the values of a policy.</summary>
    private void Fill(AiPolicyResponse policy)
    {
        _enabled = policy.Enabled;
        _allowMcp = policy.AllowExternalMcpClients;
        _providers = policy.AllowedProviders.ToList();
        _rules = policy.Rules.ToList();
        _confirmationChoices.Clear();
    }

    /// <summary>Takes the policy the server answered as the saved one. The form follows it, unless it holds changes to keep.</summary>
    private void Accept(AiPolicyResponse policy, bool keepForm)
    {
        _policy = policy;
        _saved = Snapshot(policy.Enabled, policy.AllowExternalMcpClients, policy.AllowedProviders, policy.Rules);
        Revision++;
        if (!keepForm)
        {
            Fill(policy);
        }
    }

    private async Task ChangeStateAsync(bool suspend, CancellationToken ct)
    {
        if (Busy || suspend == IsSuspended || _tenantId is not { } tenant)
        {
            return;
        }

        Start();
        try
        {
            var result = suspend
                ? await _client.SuspendPolicyAsync(tenant, ct)
                : await _client.ResumePolicyAsync(tenant, ct);
            if (result.IsSuccess && result.Value is { } policy)
            {
                Accept(policy, keepForm: IsDirty);

                // The suspension has its own notice, on every tab, for as long as it lasts.
                Message = suspend ? null : (Text("policy.resumed"), false);
            }
            else
            {
                Message = (Failure(result, "policy.state.unavailable", "policy.stateError"), true);
            }
        }
        finally
        {
            Stop();
        }
    }

    /// <summary>Reads the current page of the action log. The last request asked wins. A page that no longer exists gives way to the last one.</summary>
    private async Task ReadAuditAsync(CancellationToken ct)
    {
        if (_tenantId is not { } tenant)
        {
            return;
        }

        var request = ++_auditRequest;
        AuditLoading = true;
        Refresh();
        try
        {
            var result = await _client.ListActionsAsync(
                tenant,
                _auditPage,
                AuditPageSize,
                accessMode: _auditMode,
                withFindings: _auditFindingsOnly,
                ct: ct);
            if (request != _auditRequest)
            {
                return;
            }

            if (result is { IsSuccess: true, Value: { } log } && _auditPage > PageCountOf(log))
            {
                _auditPage = PageCountOf(log);
                await ReadAuditAsync(ct);
                return;
            }

            _audit = result.IsSuccess ? result.Value : null;
            AuditError = _audit is null ? Failure(result, "common.unavailable", "policy.audit.error") : null;
        }
        finally
        {
            if (request == _auditRequest)
            {
                AuditLoading = false;
                Refresh();
            }
        }
    }

    /// <summary>The names the host gives, read once. The log does not wait for them, and shows identifiers when they cannot be read.</summary>
    private async Task ReadMemberNamesAsync(CancellationToken ct)
    {
        if (_memberNames is not null || _listMemberNames is null || _tenantId is not { } tenant)
        {
            return;
        }

        _memberNames = new Dictionary<Guid, string>();
        try
        {
            _memberNames = await _listMemberNames(tenant, ct);
            Refresh();
        }
        catch (Exception)
        {
            // Whatever the host failure is, the names are a comfort: the identifiers stay.
        }
    }

    private void Start()
    {
        Busy = true;
        Message = null;
        Refresh();
    }

    private void Stop()
    {
        Busy = false;
        Refresh();
    }

    /// <summary>
    /// A change of the form. The last success is over. Back to the saved values, there is nothing left to save: the last refusal goes too, except a
    /// conflict, because the saved values are then outdated.
    /// </summary>
    private void Edited()
    {
        if (Message is { IsError: false })
        {
            Message = null;
        }

        if (!IsDirty && !HasConflict)
        {
            SaveError = null;
        }

        Refresh();
    }
}
