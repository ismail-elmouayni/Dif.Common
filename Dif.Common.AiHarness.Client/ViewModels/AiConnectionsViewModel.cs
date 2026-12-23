using System.Collections.ObjectModel;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The account page of the assistant: one <see cref="AiProviderCardViewModel"/> per provider (the local assistant has no key and is left out),
/// the local assistant's state for the tenant when one is given, the public server address for the MCP card, and the caller's MCP connections.
/// It keeps one provider open at a time, carries the page message and names the element that takes the focus after an action. A change made on a
/// card reloads the connections, so every card and the active provider show the new state.
/// </summary>
public sealed class AiConnectionsViewModel : AiViewModelBase
{
    private readonly IAiHarnessClient _client;
    private readonly AiViewModelOptions _options;
    private IReadOnlyList<AiConnectionResponse> _connections = [];
    private string? _focusTarget;
    private string? _message;
    private string? _mcpStatus;
    private bool _wasBusy;

    public AiConnectionsViewModel(IAiHarnessClient client, IAiTexts texts, AiViewModelOptions? options = null)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _options = options ?? new AiViewModelOptions();
        Mcp = new AiMcpConnectionsViewModel(client, texts, _options);
        Mcp.PropertyChanged += (_, _) => OnMcpChanged();
    }

    /// <summary>The providers with a card, in the order the server lists them.</summary>
    public ObservableCollection<AiProviderCardViewModel> Cards { get; } = [];

    /// <summary>The provider the assistant uses, or null when none is active.</summary>
    public AiProviderCardViewModel? ActiveCard => Cards.FirstOrDefault(card => card.IsActive);

    /// <summary>The providers the assistant does not use, in the order of the server.</summary>
    public IReadOnlyList<AiProviderCardViewModel> OtherCards => Cards.Where(card => card != ActiveCard).ToList();

    /// <summary>The provider whose step is open, or null.</summary>
    public AiProviderCardViewModel? OpenCard => Cards.FirstOrDefault(card => card.Step != AiProviderStep.None);

    /// <summary>True when no provider has a saved key.</summary>
    public bool HasNoConnection => Cards.All(card => card.Connection is null);

    /// <summary>True while an action of a provider runs. No other provider can be opened then.</summary>
    public bool Busy => Cards.Any(card => card.Busy);

    /// <summary>The result of the last action of either tab (the latest wins), announced by the page; null when there is none.</summary>
    public string? Message => _message;

    /// <summary>The caller's external MCP connections (the list of the MCP card).</summary>
    public AiMcpConnectionsViewModel Mcp { get; }

    /// <summary>The tenant whose local assistant state is shown, or null when none was given.</summary>
    public Guid? TenantId { get; private set; }

    public bool Loading { get; private set; }

    public string? LoadError { get; private set; }

    /// <summary>The local assistant's state for the tenant, or null when unknown or not asked for.</summary>
    public LocalAiStatusResponse? LocalStatus { get; private set; }

    /// <summary>The public information of the external MCP server, or null when it could not be read.</summary>
    public McpServerInfoResponse? McpServer { get; private set; }

    /// <summary>True while the information of the external MCP server is read.</summary>
    public bool McpServerLoading { get; private set; }

    /// <summary>The caller's active connection (the one the assistant uses by default), or null.</summary>
    public AiConnectionResponse? ActiveConnection => _connections.FirstOrDefault(connection => connection.IsActive);

    /// <summary>The provider of the active connection, or null.</summary>
    public string? ActiveProvider => ActiveConnection?.Provider;

    /// <summary>Raised after the server connections have been read again following a provider change.</summary>
    public event Action? ConnectionsChanged;

    /// <summary>
    /// Loads the page: the providers with their connections and, when a tenant is given, its local assistant state; and the MCP server information.
    /// The two loads are independent, so a failure of one leaves the other usable.
    /// </summary>
    public Task LoadAsync(Guid? tenantId = null, CancellationToken ct = default) =>
        Task.WhenAll(LoadProvidersAsync(tenantId, ct), LoadMcpServerAsync(ct));

    /// <summary>Reads the public information of the external MCP server.</summary>
    public async Task LoadMcpServerAsync(CancellationToken ct = default)
    {
        McpServerLoading = true;
        Refresh();
        try
        {
            var mcp = await _client.GetMcpServerInfoAsync(ct);
            McpServer = mcp.IsSuccess ? mcp.Value : null;
        }
        finally
        {
            McpServerLoading = false;
            Refresh();
        }
    }

    private async Task LoadProvidersAsync(Guid? tenantId, CancellationToken ct)
    {
        Loading = true;
        LoadError = null;
        _message = null;
        TenantId = tenantId;
        Refresh();
        try
        {
            var providers = await _client.ListProvidersAsync(ct);
            var connections = await _client.ListConnectionsAsync(ct);
            if (!providers.IsSuccess || !connections.IsSuccess)
            {
                LoadError = providers.IsUnreachable || connections.IsUnreachable
                    ? Text("common.unavailable")
                    : Text("connections.loadError");
                return;
            }

            _connections = connections.Value ?? [];
            await BuildCardsAsync(providers.Value ?? [], ct);
            await LoadLocalStatusAsync(ct);
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    /// <summary>
    /// Follows another tenant. The connections belong to the member, not to the tenant, so only the local assistant's state is read again; the open
    /// step is closed.
    /// </summary>
    public async Task ChangeTenantAsync(Guid? tenantId, CancellationToken ct = default)
    {
        if (tenantId == TenantId)
        {
            return;
        }

        TenantId = tenantId;
        _message = null;
        if (!Busy)
        {
            OpenCard?.Close();
        }

        // Nothing of the previous tenant stays on the screen while the state of the new one is read.
        LocalStatus = null;
        Refresh();
        if (!Loading)
        {
            // A load in progress reads the state of the current tenant itself.
            await LoadLocalStatusAsync(ct);
        }

        Refresh();
    }

    /// <summary>Reads the connections again and updates every card with its own connection. A failed read keeps what is shown.</summary>
    public async Task ReloadConnectionsAsync(CancellationToken ct = default)
    {
        var connections = await _client.ListConnectionsAsync(ct);
        if (connections.IsSuccess)
        {
            _connections = connections.Value ?? [];
            foreach (var card in Cards)
            {
                await card.SyncConnectionAsync(ConnectionOf(card.Provider), ct);
            }

            ConnectionsChanged?.Invoke();
        }

        Refresh();
    }

    /// <summary>The card of a provider, or null when the provider has none.</summary>
    public AiProviderCardViewModel? CardFor(string provider) => Cards.FirstOrDefault(card => card.Provider == provider);

    /// <summary>Opens a step of a provider. Any other open provider is closed first, and its unsaved key is cleared.</summary>
    public Task OpenAsync(AiProviderCardViewModel card, AiProviderStep step, CancellationToken ct = default) =>
        OpenAsync(
            card,
            () =>
            {
                if (step == AiProviderStep.Key)
                {
                    // The step already open keeps the typed key: only the focus goes back to it.
                    if (card.Step != AiProviderStep.Key)
                    {
                        card.OpenKey();
                    }

                    return Task.CompletedTask;
                }

                return card.OpenModelAsync(ct);
            });

    /// <summary>Opens the step the provider calls for: the key when it has none or a refused one, else the model.</summary>
    public Task OpenAsync(AiProviderCardViewModel card, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card.Connection is null ? OpenAsync(card, AiProviderStep.Key, ct) : OpenAsync(card, () => card.OpenManageAsync(ct));
    }

    /// <summary>Closes the open step and gives the focus back to the button that opened it.</summary>
    public void Cancel()
    {
        if (OpenCard is not { Busy: false } card)
        {
            return;
        }

        _focusTarget = !card.IsActive
            ? AiConnectionElementIds.Open(card.Provider)
            : card.Step == AiProviderStep.Key ? AiConnectionElementIds.OpenKey(card.Provider) : AiConnectionElementIds.OpenModel(card.Provider);
        card.Close();
        ClearMessage();
    }

    /// <summary>Saves the typed key. The model step follows an accepted key; a refused one gives the focus to the field to correct.</summary>
    public async Task SaveKeyAsync(AiProviderCardViewModel card, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        _message = null;
        await card.SaveKeyAsync(ct);
        _message = card.Notice;
        _focusTarget = card.Step == AiProviderStep.Model
            ? AiConnectionElementIds.Step(card.Provider)
            : card is { ConsentError: not null, KeyError: null } ? AiConnectionElementIds.Consent(card.Provider) : AiConnectionElementIds.KeyField(card.Provider);
        Refresh();
    }

    /// <summary>Uses the picked model. On success the step is closed and the page says which provider and model the assistant uses.</summary>
    public async Task UseModelAsync(AiProviderCardViewModel card, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        _message = null;
        if (await card.UseModelAsync(ct))
        {
            KeepOnlyActive(card);
            _message = Format("connections.activated", card.Info.DisplayName, card.SelectedModelName);
            _focusTarget = AiConnectionElementIds.Card(card.Provider);
        }
        else
        {
            _focusTarget = AiConnectionElementIds.Step(card.Provider);
        }

        Refresh();
    }

    /// <summary>Deletes the connection the member confirmed. On success the provider goes back to the list without a key.</summary>
    public async Task DeleteAsync(AiProviderCardViewModel card, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        _message = null;
        await card.DeleteAsync(ct);
        if (card.Connection is null)
        {
            _message = card.Notice;
            _focusTarget = AiConnectionElementIds.Card(card.Provider);
        }

        Refresh();
    }

    /// <summary>Clears the page message (the member moved on).</summary>
    public void ClearMessage()
    {
        _message = null;
        Mcp.ClearStatus();
        Refresh();
    }

    /// <summary>The id of the element that takes the focus after this render, or null. Read once by the view.</summary>
    public string? TakeFocusTarget()
    {
        var target = _focusTarget;
        _focusTarget = null;
        return target;
    }

    private async Task OpenAsync(AiProviderCardViewModel card, Func<Task> open)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (Busy)
        {
            return;
        }

        if (OpenCard is { } other && other != card)
        {
            other.Close();
        }

        _message = null;
        var opening = open();
        _focusTarget = AiConnectionElementIds.Step(card.Provider);
        Refresh();
        await opening;
        Refresh();
    }

    private async Task LoadLocalStatusAsync(CancellationToken ct)
    {
        Guid? asked;
        do
        {
            // The tenant can change while its state is read: an answer for another tenant is never shown.
            LocalStatus = null;
            asked = TenantId;
            if (asked is { } tenant)
            {
                var local = await _client.GetLocalStatusAsync(tenant, ct);
                LocalStatus = tenant == TenantId && local.IsSuccess ? local.Value : null;
            }
        }
        while (asked != TenantId);
    }

    /// <summary>The server keeps one active connection. The other cards follow even when the connections could not be read again.</summary>
    private void KeepOnlyActive(AiProviderCardViewModel card)
    {
        if (card.Connection is not { IsActive: true } active)
        {
            return;
        }

        _connections = [.. _connections.Where(item => item.Provider != card.Provider).Select(item => item with { IsActive = false }), active];
        foreach (var other in Cards.Where(other => other != card))
        {
            other.Deactivate();
        }
    }

    private AiConnectionResponse? ConnectionOf(string provider) => _connections.FirstOrDefault(connection => connection.Provider == provider);

    private async Task BuildCardsAsync(IReadOnlyList<AiProviderOnboardingResponse> providers, CancellationToken ct)
    {
        Cards.Clear();
        foreach (var info in providers.Where(info => info.Provider != _options.LocalProviderId))
        {
            var card = new AiProviderCardViewModel(_client, Texts, info, ConnectionOf(info.Provider));
            card.ConnectionChanged += () => ReloadConnectionsAsync();
            card.PropertyChanged += (_, _) => OnCardChanged();
            await card.SyncConnectionAsync(ConnectionOf(info.Provider), ct);
            Cards.Add(card);
        }
    }

    /// <summary>A new result of the MCP list replaces the page message; a cleared one leaves with its own message only.</summary>
    private void OnMcpChanged()
    {
        if (Mcp.Status != _mcpStatus)
        {
            if (Mcp.Status is not null || _message == _mcpStatus)
            {
                _message = Mcp.Status;
            }

            _mcpStatus = Mcp.Status;
        }

        Refresh();
    }

    /// <summary>A card that starts or ends an action changes what the other cards allow.</summary>
    private void OnCardChanged()
    {
        if (Busy != _wasBusy)
        {
            _wasBusy = Busy;
            Refresh();
        }
    }
}
