using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The tenant AI policy for its administrator: the enable switch, the providers allowed, the external MCP permission, the rights grid (family by
/// level, with the decision), suspend and resume, and the action log with its mode and findings filters and paging. Always-confirmed levels cannot
/// be set to allowed. The form tracks whether it differs from the saved policy, and a save that hits a version conflict is reported as such.
/// </summary>
public sealed class AiPolicyViewModel : AiViewModelBase
{
    /// <summary>The page size of the action log.</summary>
    public const int AuditPageSize = 20;

    /// <summary>The effect levels in the order of increasing effect (the order of the grid).</summary>
    public static readonly IReadOnlyList<string> Levels = ["Read", "Notify", "Propose", "Prepare", "Validate", "Transmit"];

    /// <summary>The decisions in the order of restriction.</summary>
    public static readonly IReadOnlyList<string> Decisions = ["Forbidden", "RequireConfirmation", "Allowed"];

    private readonly IAiHarnessClient _client;
    private Guid? _tenantId;
    private AiPolicyResponse? _policy;
    private AiPagedResponse<AiActionAuditResponse>? _audit;
    private List<AiPolicyRuleDto> _rules = [];
    private List<string> _providers = [];
    private bool _enabled;
    private bool _allowMcp;
    private string? _auditMode;
    private bool _auditFindingsOnly;
    private int _auditPage = 1;
    private string _saved = string.Empty;
    private string? _auditError;

    public AiPolicyViewModel(IAiHarnessClient client, IAiTexts texts)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public Guid? TenantId => _tenantId;

    public bool Loading { get; private set; }

    /// <summary>True when the caller is not the administrator of the tenant: the view shows the forbidden state.</summary>
    public bool Forbidden { get; private set; }

    public string? LoadError { get; private set; }

    public bool Busy { get; private set; }

    /// <summary>The result of the last change: the text and whether it is an error.</summary>
    public (string Text, bool IsError)? Message { get; private set; }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            Refresh();
        }
    }

    public bool AllowExternalMcp
    {
        get => _allowMcp;
        set
        {
            _allowMcp = value;
            Refresh();
        }
    }

    public DateTimeOffset? SuspendedAt => _policy?.SuspendedAt;

    public bool IsSuspended => _policy?.SuspendedAt is not null;

    public IReadOnlyList<string> AllowedProviders => _providers;

    public IReadOnlyList<AiPolicyRuleDto> Rules => _rules;

    /// <summary>The families of the rules, in the order of the server.</summary>
    public IReadOnlyList<string> Families => _rules.Select(rule => rule.Family).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>The levels the policy has rules for, in the order of the grid.</summary>
    public IReadOnlyList<string> VisibleLevels => Levels.Where(level => _rules.Any(rule => rule.Level == level)).ToList();

    /// <summary>True when the form differs from the saved policy.</summary>
    public bool IsDirty => Snapshot() != _saved;

    public IReadOnlyList<AiActionAuditResponse> AuditRows => _audit?.Items ?? [];

    public int AuditPage => _auditPage;

    public int AuditTotal => _audit?.TotalCount ?? 0;

    public int AuditPageCount => Math.Max(1, (int)Math.Ceiling(AuditTotal / (double)AuditPageSize));

    /// <summary>The mode filter of the log: null for all modes, or <see cref="AiNames.AccessModes"/>.</summary>
    public string? AuditMode => _auditMode;

    /// <summary>True to keep only the actions with a review finding.</summary>
    public bool AuditFindingsOnly => _auditFindingsOnly;

    public string? AuditError => _auditError;

    /// <summary>The decision of a family and level; none is forbidden.</summary>
    public string DecisionOf(string family, string level) =>
        _rules.FirstOrDefault(rule => rule.Family == family && rule.Level == level)?.Decision ?? "Forbidden";

    /// <summary>The effect levels that always need a human confirmation: they can never be allowed without one.</summary>
    public static bool IsAlwaysConfirmed(string level) => level is "Validate" or "Transmit";

    /// <summary>Whether a decision may be set on a cell: an always-confirmed level cannot be allowed.</summary>
    public static bool CanSetDecision(string level, string decision) => !(decision == "Allowed" && IsAlwaysConfirmed(level));

    /// <summary>Sets the decision of one cell of the grid. A refused change (an always-confirmed level allowed) leaves the cell as it was.</summary>
    public void SetDecision(string family, string level, string decision)
    {
        var index = _rules.FindIndex(rule => rule.Family == family && rule.Level == level);
        if (index >= 0 && CanSetDecision(level, decision))
        {
            _rules[index] = _rules[index] with { Decision = decision };
            Refresh();
        }
    }

    public void ToggleProvider(string provider, bool allowed)
    {
        _providers.RemoveAll(item => item == provider);
        if (allowed)
        {
            _providers.Add(provider);
        }

        Refresh();
    }

    /// <summary>Reads the policy of the tenant, then its local state and the first page of the action log.</summary>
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
                return;
            }

            if (!result.IsSuccess || result.Value is null)
            {
                LoadError = Failure(result, "policy.unavailable", "policy.loadError");
                return;
            }

            Apply(result.Value);
            await LoadAuditAsync(ct);
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    /// <summary>Saves the form as the tenant policy. A version conflict is reported as such: the policy must be read again.</summary>
    public async Task SaveAsync(CancellationToken ct = default)
    {
        if (_tenantId is not { } tenant)
        {
            return;
        }

        Busy = true;
        Message = null;
        Refresh();
        try
        {
            var result = await _client.UpdatePolicyAsync(tenant, new UpdateAiPolicyRequest(_enabled, _providers.ToList(), _rules.ToList(), _allowMcp), ct);
            if (result.IsSuccess && result.Value is { } policy)
            {
                Apply(policy);
                Message = (Text("policy.saved"), false);
            }
            else
            {
                var text = result.IsUnreachable
                    ? Text("policy.save.unavailable")
                    : result.IsConflict
                        ? Text("policy.save.conflict")
                        : result.Message ?? Text("policy.saveError");
                Message = (text, true);
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    public Task SuspendAsync(CancellationToken ct = default) => ChangeStateAsync(suspend: true, ct);

    public Task ResumeAsync(CancellationToken ct = default) => ChangeStateAsync(suspend: false, ct);

    public async Task ChangeAuditPageAsync(int page, CancellationToken ct = default)
    {
        _auditPage = page;
        await ReloadAuditAsync(ct);
    }

    /// <summary>The mode filter of the log. A change starts again from the first page.</summary>
    public async Task SetAuditModeAsync(string? mode, CancellationToken ct = default)
    {
        _auditMode = string.IsNullOrEmpty(mode) ? null : mode;
        _auditPage = 1;
        await ReloadAuditAsync(ct);
    }

    /// <summary>The findings filter of the log. It combines with the mode filter.</summary>
    public async Task SetAuditFindingsOnlyAsync(bool findingsOnly, CancellationToken ct = default)
    {
        _auditFindingsOnly = findingsOnly;
        _auditPage = 1;
        await ReloadAuditAsync(ct);
    }

    private void Apply(AiPolicyResponse policy)
    {
        _policy = policy;
        _enabled = policy.Enabled;
        _allowMcp = policy.AllowExternalMcpClients;
        _providers = policy.AllowedProviders.ToList();
        _rules = policy.Rules.ToList();
        _saved = Snapshot();
    }

    private string Snapshot()
    {
        var providers = string.Join(',', _providers.OrderBy(provider => provider, StringComparer.Ordinal));
        var rules = string.Join(';', _rules.Select(rule => $"{rule.Family}/{rule.Level}={rule.Decision}"));
        return $"{_enabled}|{_allowMcp}|{providers}|{rules}";
    }

    private async Task ChangeStateAsync(bool suspend, CancellationToken ct)
    {
        if (_tenantId is not { } tenant)
        {
            return;
        }

        Busy = true;
        Message = null;
        Refresh();
        try
        {
            var result = suspend
                ? await _client.SuspendPolicyAsync(tenant, ct)
                : await _client.ResumePolicyAsync(tenant, ct);
            if (result.IsSuccess && result.Value is { } policy)
            {
                Apply(policy);
                Message = (Text(suspend ? "policy.suspended" : "policy.resumed"), false);
            }
            else
            {
                Message = (Failure(result, "policy.state.unavailable", "policy.stateError"), true);
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    private async Task LoadAuditAsync(CancellationToken ct)
    {
        if (_tenantId is not { } tenant)
        {
            return;
        }

        var result = await _client.ListActionsAsync(
            tenant,
            _auditPage,
            AuditPageSize,
            accessMode: _auditMode,
            withFindings: _auditFindingsOnly,
            ct: ct);
        if (result.IsSuccess && result.Value is { } value)
        {
            _audit = value;
            _auditError = null;
        }
        else
        {
            _audit = null;
            _auditError = Failure(result, "common.unavailable", "policy.audit.error");
        }
    }

    private async Task ReloadAuditAsync(CancellationToken ct)
    {
        Busy = true;
        Refresh();
        try
        {
            await LoadAuditAsync(ct);
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }
}
