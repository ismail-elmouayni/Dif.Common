using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// One pending action shown for the member's decision: the summary lines, the consequences, the review report, the expiry, the attestation
/// checkbox, and the approve, refuse and recheck actions. Every outcome is read from the server: a decision that got no answer reloads the real
/// state instead of assuming it, and a version conflict is shown as "the data changed, nothing was run".
/// </summary>
public sealed class AiConfirmationViewModel : AiViewModelBase
{
    private readonly IAiHarnessClient _client;
    private Guid? _tenantId;
    private Guid _actionId;
    private AiActionResponse? _action;
    private bool _attested;
    private bool _busy;
    private string? _error;

    public AiConfirmationViewModel(IAiHarnessClient client, IAiTexts texts)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    /// <summary>Raised after each decision attempt, success or failure, so the host reloads its pending list (AC-6.c).</summary>
    public event Func<Task>? DecisionAttempted;

    public AiActionResponse? Action => _action;

    /// <summary>True when the action could not be read: the view shows the load error, never an empty summary.</summary>
    public bool LoadFailed { get; private set; }

    public bool Loading { get; private set; }

    public bool Busy => _busy;

    public string? Error => _error;

    /// <summary>The member's checkbox: "the amounts above are accurate". Set by the member only, never by the model.</summary>
    public bool Attested => _attested;

    public string Title => _action is null ? string.Empty : Format("confirm.title", Label("capability", _action.Capability));

    public string StatusText => _action is null ? string.Empty : AiStatePresentation.ActionStatusKey(_action.Status) is { } key ? Text(key) : string.Empty;

    public AiTone StatusTone => _action is null ? AiTone.Muted : AiStatePresentation.ActionTone(_action.Status);

    /// <summary>The decision is possible while the action awaits it, no call runs, and the attestation is given when the action requires it.</summary>
    public bool CanDecide => _action is { Status: AiNames.ActionStatuses.AwaitingConfirmation }
        && !_busy
        && (!_action.RequiresAttestation || _attested);

    /// <summary>The text of the reason the action ended without a run, or null when there is none.</summary>
    public string? ReasonText => _action?.ReasonCode is { } code ? Label("confirm.reason", code) : null;

    public IReadOnlyList<AiReviewItemDto> Findings => _action?.Findings ?? [];

    public IReadOnlyList<AiReviewCheckDto> Checks => _action?.Checks ?? [];

    /// <summary>Reads the action of the tenant with its real state.</summary>
    public async Task LoadAsync(Guid tenantId, Guid actionId, CancellationToken ct = default)
    {
        if (actionId != _actionId)
        {
            _attested = false;
        }

        _tenantId = tenantId;
        _actionId = actionId;
        _error = null;
        Loading = true;
        Refresh();
        try
        {
            var result = await _client.GetActionAsync(tenantId, actionId, ct);
            LoadFailed = !result.IsSuccess || result.Value is null;
            _action = LoadFailed ? null : result.Value;
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    public void SetAttested(bool attested)
    {
        _attested = attested;
        Refresh();
    }

    public Task ApproveAsync(CancellationToken ct = default) => DecideAsync(approve: true, ct);

    public Task RefuseAsync(CancellationToken ct = default) => DecideAsync(approve: false, ct);

    /// <summary>Re-checks a pending action against its target state (the fingerprint of the server is compared again).</summary>
    public async Task RecheckAsync(CancellationToken ct = default)
    {
        if (_busy || _tenantId is not { } tenant)
        {
            return;
        }

        _busy = true;
        _error = null;
        Refresh();
        try
        {
            var result = await _client.RecheckActionAsync(tenant, _actionId, ct);
            if (result.IsSuccess && result.Value is { } updated)
            {
                _action = updated;
            }
            else
            {
                _error = result.IsUnreachable || result.Message is null
                    ? Text("confirm.error.recheck")
                    : result.Message;
            }
        }
        finally
        {
            _busy = false;
            Refresh();
        }
    }

    private async Task DecideAsync(bool approve, CancellationToken ct)
    {
        if (_busy || _action is null || _tenantId is not { } tenant)
        {
            return;
        }

        _busy = true;
        _error = null;
        Refresh();
        try
        {
            // The attestation is only the member's checkbox, never a value the model supplied.
            var result = await _client.DecideActionAsync(tenant, _actionId, new DecideAiActionRequest(approve, _attested), ct);
            if (result.IsSuccess && result.Value is { } updated)
            {
                _action = updated;
            }
            else if (result.IsUnreachable)
            {
                await LoadAsync(tenant, _actionId, ct);
                _error = Text("confirm.error.noAnswer");
            }
            else if (result.IsConflict)
            {
                _error = Text("confirm.reason.data_changed");
            }
            else
            {
                _error = result.IsForbidden
                    ? Text("confirm.error.forbidden")
                    : result.Message ?? Text("confirm.error.generic");
            }
        }
        finally
        {
            _busy = false;
            Refresh();
        }

        if (DecisionAttempted is { } attempted)
        {
            await attempted();
        }
    }
}
