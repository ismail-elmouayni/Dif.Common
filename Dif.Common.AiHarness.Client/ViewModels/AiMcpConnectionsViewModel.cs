using CommunityToolkit.Mvvm.Input;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The external MCP connections as a list: the caller's own connections (revocable, with a confirmation) or, with a tenant, the tenant's
/// connections read-only for its administrator. Paged from the start; a revocation takes effect on the next call of the client.
/// </summary>
public sealed class AiMcpConnectionsViewModel : AiViewModelBase
{
    /// <summary>The page size of the list.</summary>
    public const int PageSize = 20;

    private readonly IAiHarnessClient _client;
    private readonly TimeProvider _clock;
    private AiPagedResponse<McpConnectionResponse>? _page;
    private int _pageNumber = 1;
    private Guid? _focusRow;

    public AiMcpConnectionsViewModel(IAiHarnessClient client, IAiTexts texts, AiViewModelOptions? options = null)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _clock = (options ?? new AiViewModelOptions()).Clock;
        RevokeCommand = new AsyncRelayCommand(() => ConfirmRevokeAsync(), () => !Busy && PendingRevoke is not null);
    }

    /// <summary>The command of the revocation confirmation.</summary>
    public AsyncRelayCommand RevokeCommand { get; }

    /// <summary>The tenant of the read-only list, or null for the caller's own connections.</summary>
    public Guid? TenantId { get; private set; }

    /// <summary>True for the tenant list: read-only, shown to its administrator.</summary>
    public bool IsTenantMode => TenantId is not null;

    public IReadOnlyList<McpConnectionResponse> Items => _page?.Items ?? [];

    public int PageNumber => _pageNumber;

    public int TotalCount => _page?.TotalCount ?? 0;

    public int PageCount => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    public bool HasPrevious => _pageNumber > 1;

    public bool HasNext => _pageNumber < PageCount;

    public bool Loading { get; private set; } = true;

    public bool Busy { get; private set; }

    public string? Error { get; private set; }

    public string? Status { get; private set; }

    /// <summary>The connection waiting for the revocation confirmation, or null.</summary>
    public McpConnectionResponse? PendingRevoke { get; private set; }

    /// <summary>Loads the first page of the caller's connections (tenant null) or of the tenant's connections.</summary>
    public async Task LoadAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        TenantId = tenantId;
        _pageNumber = 1;
        Status = null;
        await LoadPageAsync(ct);
    }

    public async Task ChangePageAsync(int page, CancellationToken ct = default)
    {
        _pageNumber = page;
        Busy = true;
        Refresh();
        try
        {
            await LoadPageAsync(ct);
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    /// <summary>Whether the member may revoke a connection: its own, not yet revoked or expired, and never in the tenant list.</summary>
    public bool CanRevoke(McpConnectionResponse connection) => !IsTenantMode && AiStatePresentation.McpCanRevoke(connection.State);

    /// <summary>Clears the result of the last revocation (the member moved on).</summary>
    public void ClearStatus()
    {
        Status = null;
        Refresh();
    }

    public void AskRevoke(McpConnectionResponse connection)
    {
        Status = null;
        PendingRevoke = connection;
        Refresh();
    }

    public void CancelRevoke()
    {
        PendingRevoke = null;
        Refresh();
    }

    /// <summary>Revokes the connection the member confirmed, then reads the list again.</summary>
    public async Task ConfirmRevokeAsync(CancellationToken ct = default)
    {
        if (Busy || PendingRevoke is not { } pending)
        {
            return;
        }

        Busy = true;
        Error = null;
        Refresh();
        try
        {
            var result = await _client.RevokeMcpConnectionAsync(pending.Id, ct);
            PendingRevoke = null;
            if (result.IsSuccess)
            {
                Status = Format("mcp.revoke.status", pending.ClientName);
                await LoadPageAsync(ct);
            }
            else
            {
                Error = Failure(result, "mcp.revoke.unavailable", "mcp.revoke.error");
            }
        }
        finally
        {
            Busy = false;
            _focusRow = pending.Id;
            Refresh();
        }
    }

    /// <summary>
    /// The connection whose row takes the focus after this render, or null. The revoke button leaves with the revocation, so the focus stays on its
    /// row. Read once by the view.
    /// </summary>
    public Guid? TakeFocusRow()
    {
        var row = _focusRow;
        _focusRow = null;
        return row;
    }

    public string StateText(McpConnectionResponse connection) => Text(AiStatePresentation.McpStateKey(connection.State));

    public AiTone StateTone(McpConnectionResponse connection) => AiStatePresentation.McpStateTone(connection.State);

    /// <summary>The rights of a connection in short.</summary>
    public string ScopeText(McpConnectionResponse connection) => Text(AiStatePresentation.McpAccessKey(connection.Scopes));

    /// <summary>When the connection was last used: today or yesterday with the time, a date, or never.</summary>
    public string LastUsedText(McpConnectionResponse connection) => connection.LastUsedAt is { } used
        ? Format("mcp.lastUsed", AiStatePresentation.RelativeDateTime(Texts, used, _clock, timeWhenOlder: false))
        : Text("mcp.neverUsed");

    /// <summary>The sentence of the revocation confirmation: what the client loses, and what is not undone.</summary>
    public string RevokeMessage(McpConnectionResponse connection) => Format("mcp.revoke.message", connection.ClientName);

    private async Task LoadPageAsync(CancellationToken ct)
    {
        Loading = true;
        Error = null;
        Refresh();
        try
        {
            var result = TenantId is { } tenant
                ? await _client.ListTenantMcpConnectionsAsync(tenant, _pageNumber, PageSize, ct)
                : await _client.ListMcpConnectionsAsync(_pageNumber, PageSize, ct);
            if (result.IsSuccess && result.Value is { } value)
            {
                _page = value;
            }
            else
            {
                Error = Failure(result, "common.unavailable", IsTenantMode ? "mcp.loadError.tenant" : "mcp.loadError");
            }
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    protected override void Refresh()
    {
        base.Refresh();
        RevokeCommand.NotifyCanExecuteChanged();
    }
}
