using System.Collections.ObjectModel;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The account page of the assistant: one <see cref="AiProviderCardViewModel"/> per provider (the local assistant has no key and is left out),
/// the local assistant's state for the tenant when one is given, the public server address for the MCP card, and the caller's MCP connections.
/// A change made on a card reloads the connections, so every card and the active provider show the new state.
/// </summary>
public sealed class AiConnectionsViewModel : AiViewModelBase
{
    private readonly IAiHarnessClient _client;
    private readonly AiViewModelOptions _options;
    private IReadOnlyList<AiConnectionResponse> _connections = [];

    public AiConnectionsViewModel(IAiHarnessClient client, IAiTexts texts, AiViewModelOptions? options = null)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _options = options ?? new AiViewModelOptions();
        Mcp = new AiMcpConnectionsViewModel(client, texts);
    }

    /// <summary>The providers with a card, in the order the server lists them.</summary>
    public ObservableCollection<AiProviderCardViewModel> Cards { get; } = [];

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

    /// <summary>The caller's active connection (the one the assistant uses by default), or null.</summary>
    public AiConnectionResponse? ActiveConnection => _connections.FirstOrDefault(connection => connection.IsActive);

    /// <summary>The provider of the active connection, or null.</summary>
    public string? ActiveProvider => ActiveConnection?.Provider;

    /// <summary>Loads the providers, the connections, the MCP server information and, when a tenant is given, its local assistant state.</summary>
    public async Task LoadAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        Loading = true;
        LoadError = null;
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
            var mcp = await _client.GetMcpServerInfoAsync(ct);
            McpServer = mcp.IsSuccess ? mcp.Value : null;
            LocalStatus = null;
            if (tenantId is { } tenant)
            {
                var local = await _client.GetLocalStatusAsync(tenant, ct);
                LocalStatus = local.IsSuccess ? local.Value : null;
            }
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    /// <summary>Reads the connections again and updates every card with its own connection.</summary>
    public async Task ReloadConnectionsAsync(CancellationToken ct = default)
    {
        var connections = await _client.ListConnectionsAsync(ct);
        if (connections.IsSuccess)
        {
            _connections = connections.Value ?? [];
        }

        foreach (var card in Cards)
        {
            await card.SyncConnectionAsync(ConnectionOf(card.Provider), ct);
        }

        Refresh();
    }

    /// <summary>The card of a provider, or null when the provider has none.</summary>
    public AiProviderCardViewModel? CardFor(string provider) => Cards.FirstOrDefault(card => card.Provider == provider);

    private AiConnectionResponse? ConnectionOf(string provider) => _connections.FirstOrDefault(connection => connection.Provider == provider);

    private async Task BuildCardsAsync(IReadOnlyList<AiProviderOnboardingResponse> providers, CancellationToken ct)
    {
        Cards.Clear();
        foreach (var info in providers.Where(info => info.Provider != _options.LocalProviderId))
        {
            var card = new AiProviderCardViewModel(_client, Texts, info, ConnectionOf(info.Provider));
            card.ConnectionChanged += () => ReloadConnectionsAsync();
            await card.SyncConnectionAsync(ConnectionOf(info.Provider), ct);
            Cards.Add(card);
        }
    }
}
