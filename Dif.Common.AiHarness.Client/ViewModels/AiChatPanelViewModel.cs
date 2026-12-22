using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.Input;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The assistant panel: the conversations of the tenant, the messages of the shown one, the composer and its send/stop, the status line of the
/// tenant and of the local assistant, and the notices. Each tenant change starts a new generation: an answer that comes back for the previous
/// tenant is dropped, so a conversation is never shown or reused across tenants. A running turn is followed by polling the messages the server
/// appends (tool calls, confirmations) until the answer comes back.
/// </summary>
public sealed class AiChatPanelViewModel : AiViewModelBase, IDisposable
{
    private readonly IAiHarnessClient _client;
    private readonly AiViewModelOptions _options;
    private readonly HashSet<Guid> _messageIds = [];
    private CancellationTokenSource? _statusCts;
    private Task? _statusPoll;
    private Guid? _tenantId;
    private bool _isAdministrator;
    private bool _isOpen;
    private int _generation;
    private bool _statusLoaded;
    private bool _conversationsLoaded;
    private Guid? _loadedConversationId;
    private bool _showHistory;
    private AiTenantStatusResponse? _tenantStatus;
    private AiConnectionResponse? _connection;
    private LocalAiStatusResponse? _local;
    private bool _localFailed;
    private string? _selectedProvider;
    private string _draft = string.Empty;
    private string? _error;
    private string? _turnState;
    private string? _turnNotice;
    private bool _isBusy;

    public AiChatPanelViewModel(IAiHarnessClient client, IAiTexts texts, AiViewModelOptions? options = null)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _options = options ?? new AiViewModelOptions();
        SendCommand = new AsyncRelayCommand(() => SendAsync(), () => CanSend);
        NewConversationCommand = new AsyncRelayCommand(() => NewConversationAsync(), () => CanChat && !_isBusy);
        StopCommand = new AsyncRelayCommand(() => StopAsync(), () => _isBusy);
    }

    public AsyncRelayCommand SendCommand { get; }

    public AsyncRelayCommand NewConversationCommand { get; }

    public AsyncRelayCommand StopCommand { get; }

    public Guid? TenantId => _tenantId;

    /// <summary>True when the caller administers the tenant: the notices then link to the policy page.</summary>
    public bool IsAdministrator => _isAdministrator;

    public bool IsOpen => _isOpen;

    public ObservableCollection<AiConversationResponse> Conversations { get; } = [];

    public ObservableCollection<AiMessageResponse> Messages { get; } = [];

    public Guid? CurrentConversationId { get; private set; }

    public AiConversationResponse? CurrentConversation => Conversations.FirstOrDefault(conversation => conversation.Id == CurrentConversationId);

    public bool ShowHistory => _showHistory;

    /// <summary>The text of the composer. Bound by the view.</summary>
    public string Draft
    {
        get => _draft;
        set
        {
            _draft = value ?? string.Empty;
            Refresh();
        }
    }

    public string? Error => _error;

    /// <summary>The notice of the last turn when it did not complete (a limit, a stop, a provider error, a confirmation to come).</summary>
    public string? TurnNotice => _turnNotice;

    public bool IsBusy => _isBusy;

    /// <summary>The caller's active connection, or null when none is configured.</summary>
    public AiConnectionResponse? ActiveConnection => _connection;

    public AiTenantStatusResponse? TenantStatus => _tenantStatus;

    public LocalAiStatusResponse? LocalStatus => _local;

    /// <summary>True when the local assistant's state could not be read: the line then says so and never shows a previous "ready".</summary>
    public bool LocalFailed => _localFailed;

    /// <summary>The provider the member picked for the next conversation, or null for the default.</summary>
    public string? SelectedProvider => _selectedProvider;

    /// <summary>True when the tenant policy lists the local provider for the caller. Availability gives no right.</summary>
    public bool LocalAllowed => _options.LocalProviderId is { } local && _tenantStatus?.AllowedProviders.Contains(local) == true;

    /// <summary>True when the local provider can be used now: allowed and offered by the service.</summary>
    public bool LocalUsable => LocalAllowed && _local is { Offered: true };

    /// <summary>True when the local model is provisional and the evaluation mode is off: no conversation can start on it.</summary>
    public bool LocalBlocked => _local is { Provisional: true, EvaluationMode: false };

    /// <summary>The local assistant can take a message: usable, validated, and ready or busy (a busy engine queues the turn).</summary>
    public bool LocalReady => LocalUsable && !LocalBlocked && _local?.State is AiNames.LocalStates.Ready or AiNames.LocalStates.Busy;

    /// <summary>The provider of the next conversation: the member's choice, else the active connection, else the local one when allowed.</summary>
    public string? NewProvider => _selectedProvider ?? _connection?.Provider ?? (LocalAllowed ? _options.LocalProviderId : null);

    /// <summary>The provider of the shown conversation, or of the next one when none is selected.</summary>
    public string? CurrentProvider => CurrentConversation?.Provider ?? NewProvider;

    public bool ShowsLocal => _options.LocalProviderId is { } local && CurrentProvider == local;

    /// <summary>The choice between two usable providers, offered only before a conversation is selected: an explicit choice, no silent default.</summary>
    public bool ShowsProviderChoice => CurrentConversationId is null && _connection is not null && LocalUsable;

    public string ModelText => ShowsLocal
        ? LocalModelText
        : CurrentConversation?.ModelId ?? _connection?.ModelId ?? Text("common.none");

    /// <summary>The name and version of the local assistant's model, from its status, or the model frozen in the conversation.</summary>
    public string LocalModelText => _local is { ModelId: { } modelId } localStatus
        ? (localStatus.ModelVersion is { } version ? Format("chat.model.version", modelId, version) : modelId)
        : CurrentConversation?.ModelId ?? Text("chat.model.unverified");

    /// <summary>True when a message can be sent: a tenant the AI is enabled for and not suspended, and a usable provider for the shown conversation.</summary>
    public bool CanChat => _tenantId is not null
        && _tenantStatus is { Enabled: true, Suspended: false }
        && (ShowsLocal ? LocalReady : _connection is not null);

    public bool CanSend => CanChat && !_isBusy && _draft.Trim().Length > 0;

    /// <summary>The notice of the panel: the tenant, its suspension or activation, the connection, the last turn. Null when there is nothing to say.</summary>
    public AiNotice? Notice
    {
        get
        {
            if (_tenantId is null)
            {
                return new AiNotice(Text("chat.notice.noTenant"), AiNoticeSeverity.Info);
            }

            if (_tenantStatus is { Suspended: true })
            {
                return new AiNotice(Text("chat.notice.suspended"), AiNoticeSeverity.Warning, LinksToPolicy: _isAdministrator);
            }

            if (_tenantStatus is { Enabled: false })
            {
                return new AiNotice(Text("chat.notice.disabled"), AiNoticeSeverity.Warning, LinksToPolicy: _isAdministrator);
            }

            // The local assistant explains its own state in the status line: no connection prompt for it.
            if (!ShowsLocal && _connection is null)
            {
                return new AiNotice(Text("chat.notice.noConnection"), AiNoticeSeverity.Info, LinksToConnections: true);
            }

            if (_turnNotice is not null && _turnState is not null && _turnState != AiNames.TurnStates.Completed)
            {
                return new AiNotice(_turnNotice, _turnState == AiNames.TurnStates.ProviderError ? AiNoticeSeverity.Error : AiNoticeSeverity.Warning);
            }

            return null;
        }
    }

    /// <summary>The local assistant's status line: exactly one message, with the severity of its state.</summary>
    public AiNotice? LocalLine
    {
        get
        {
            if (_localFailed)
            {
                return new AiNotice(Text("local.state.unknown"), AiNoticeSeverity.Error);
            }

            if (_tenantStatus is null || _local is null && LocalAllowed)
            {
                return new AiNotice(Text("local.checking"), AiNoticeSeverity.Info);
            }

            if (!LocalAllowed)
            {
                return new AiNotice(Text("chat.notice.localDenied"), AiNoticeSeverity.Warning, LinksToPolicy: _isAdministrator);
            }

            if (_local is not { } status)
            {
                return new AiNotice(Text("local.checking"), AiNoticeSeverity.Info);
            }

            if (!status.Offered)
            {
                return new AiNotice(Text("local.disabled"), AiNoticeSeverity.Warning);
            }

            if (LocalBlocked)
            {
                return new AiNotice(Text("local.notValidated"), AiNoticeSeverity.Warning);
            }

            return new AiNotice(Text(AiStatePresentation.LocalStateKey(status.State)), AiStatePresentation.LocalStateSeverity(status.State));
        }
    }

    /// <summary>The label of a message kind, shown above the message.</summary>
    public string KindLabel(AiMessageResponse message) => Text(AiStatePresentation.MessageKindKey(message.Kind));

    /// <summary>The capability named by a tool call's JSON envelope, as a label; the raw content when it has no capability.</summary>
    public string ToolCallCapability(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            return document.RootElement.TryGetProperty("capability", out var name) && name.ValueKind == JsonValueKind.String
                ? Label("capability", name.GetString() ?? string.Empty)
                : content;
        }
        catch (JsonException)
        {
            return content;
        }
    }

    /// <summary>Opens the panel: the conversations, the tenant status and the local state are read for the tenant.</summary>
    public async Task OpenAsync(CancellationToken ct = default)
    {
        if (!_isOpen)
        {
            _isOpen = true;
            _statusLoaded = false;
        }

        await SyncAsync(ct);
    }

    public void Close()
    {
        _isOpen = false;
        StopStatusPolling();
        Refresh();
    }

    /// <summary>Selects the tenant and whether the caller administers it. A different tenant starts a new generation and clears what was shown.</summary>
    public async Task SetTenantAsync(Guid? tenantId, bool isAdministrator = false, CancellationToken ct = default)
    {
        _isAdministrator = isAdministrator;
        if (tenantId != _tenantId)
        {
            _tenantId = tenantId;
            _generation++;
            StopStatusPolling();
            ResetState();
        }

        Refresh();
        if (_isOpen)
        {
            await SyncAsync(ct);
        }
    }

    public void SelectProvider(string? provider)
    {
        _selectedProvider = string.IsNullOrEmpty(provider) ? null : provider;
        Refresh();
    }

    /// <summary>Sends the composer text and runs its turn. The text returns to the composer when the turn could not start.</summary>
    public async Task SendAsync(CancellationToken ct = default)
    {
        var text = _draft.Trim();
        if (text.Length == 0 || !CanChat || _isBusy || _tenantId is not { } tenant)
        {
            return;
        }

        var generation = _generation;
        _draft = string.Empty;
        _error = null;
        _turnNotice = null;
        _turnState = null;
        _isBusy = true;
        Refresh();
        try
        {
            var conversationId = CurrentConversationId;
            if (conversationId is null)
            {
                var created = await CreateConversationAsync(tenant, ct);
                if (generation != _generation)
                {
                    return;
                }

                if (!created.IsSuccess || created.Value is null)
                {
                    _error = Failure(created, "chat.error.unavailable", "chat.error.create");
                    _draft = text;
                    return;
                }

                AdoptConversation(created.Value);
                conversationId = created.Value.Id;
            }

            using var polling = new CancellationTokenSource();
            var poll = PollWhileBusyAsync(tenant, conversationId.Value, generation, polling.Token);
            try
            {
                var turn = await _client.SendMessageAsync(tenant, conversationId.Value, text, ct);
                if (generation != _generation)
                {
                    return;
                }

                if (turn.IsSuccess && turn.Value is { } value)
                {
                    Merge(value.Messages);
                    _turnState = value.TurnState;
                    _turnNotice = value.Notice ?? TurnStateText(value.TurnState);
                }
                else if (turn.IsUnreachable)
                {
                    // The server may still have run the turn: the messages are read back rather than assumed (AC-9).
                    _error = Text("chat.error.noAnswer");
                    await LoadMessagesAsync(tenant, conversationId.Value, generation, ct);
                }
                else
                {
                    _error = Failure(turn, "chat.error.unavailable", "chat.error.send");
                    _draft = text;
                }
            }
            finally
            {
                polling.Cancel();
                await poll;
            }
        }
        finally
        {
            if (generation == _generation)
            {
                _isBusy = false;
            }

            Refresh();
        }
    }

    /// <summary>Starts a new conversation with the provider the member chose, and shows it.</summary>
    public async Task NewConversationAsync(CancellationToken ct = default)
    {
        if (!CanChat || _isBusy || _tenantId is not { } tenant)
        {
            return;
        }

        var generation = _generation;
        var created = await CreateConversationAsync(tenant, ct);
        if (generation != _generation)
        {
            return;
        }

        if (created.IsSuccess && created.Value is { } conversation)
        {
            AdoptConversation(conversation);
            _turnNotice = null;
            _showHistory = false;
        }
        else
        {
            _error = Failure(created, "chat.error.unavailable", "chat.error.create");
        }

        Refresh();
    }

    /// <summary>Asks the running turn of the shown conversation to stop.</summary>
    public async Task StopAsync(CancellationToken ct = default)
    {
        if (_tenantId is not { } tenant || CurrentConversationId is not { } conversation)
        {
            return;
        }

        var result = await _client.StopTurnAsync(tenant, conversation, ct);
        if (!result.IsSuccess)
        {
            _error = Failure(result, "chat.error.unavailable", "chat.error.stop");
        }

        Refresh();
    }

    /// <summary>Shows a conversation of the list and loads its messages.</summary>
    public async Task OpenConversationAsync(Guid conversationId, CancellationToken ct = default)
    {
        _showHistory = false;
        _turnNotice = null;
        CurrentConversationId = conversationId;
        await SyncAsync(ct);
    }

    public async Task DeleteConversationAsync(Guid conversationId, CancellationToken ct = default)
    {
        if (_tenantId is not { } tenant)
        {
            return;
        }

        var result = await _client.DeleteConversationAsync(tenant, conversationId, ct);
        if (!result.IsSuccess)
        {
            _error = Failure(result, "chat.error.unavailable", "chat.error.delete");
            Refresh();
            return;
        }

        if (Conversations.FirstOrDefault(conversation => conversation.Id == conversationId) is { } removed)
        {
            Conversations.Remove(removed);
        }

        if (CurrentConversationId == conversationId)
        {
            CurrentConversationId = null;
            _loadedConversationId = null;
            ClearMessages();
        }

        Refresh();
    }

    public async Task ToggleHistoryAsync(CancellationToken ct = default)
    {
        _showHistory = !_showHistory;
        if (_showHistory && !_conversationsLoaded && _tenantId is { } tenant)
        {
            await LoadConversationsAsync(tenant, _generation, ct);
        }

        Refresh();
    }

    /// <summary>Stops the background polling of the local state.</summary>
    public void Dispose() => StopStatusPolling();

    /// <summary>Brings the state in line with the open panel and the selected tenant: the conversations once, the status on each opening, the messages of the shown conversation once.</summary>
    private async Task SyncAsync(CancellationToken ct)
    {
        if (!_isOpen || _tenantId is not { } tenant)
        {
            Refresh();
            return;
        }

        var generation = _generation;
        if (!_conversationsLoaded)
        {
            await LoadConversationsAsync(tenant, generation, ct);
        }

        if (generation == _generation && !_statusLoaded)
        {
            await LoadStatusAsync(tenant, generation, ct);
        }

        if (generation == _generation && CurrentConversationId != _loadedConversationId)
        {
            _loadedConversationId = CurrentConversationId;
            ClearMessages();
            if (CurrentConversationId is { } conversation)
            {
                await LoadMessagesAsync(tenant, conversation, generation, ct);
            }
        }

        if (generation == _generation)
        {
            UpdateStatusPolling();
        }

        Refresh();
    }

    private async Task LoadConversationsAsync(Guid tenant, int generation, CancellationToken ct)
    {
        _conversationsLoaded = true;
        var page = await _client.ListConversationsAsync(tenant, ct: ct);
        if (generation != _generation)
        {
            return;
        }

        if (page.IsSuccess && page.Value is { } value)
        {
            Conversations.Clear();
            foreach (var conversation in value.Items)
            {
                Conversations.Add(conversation);
            }
        }
        else if (page.IsUnreachable)
        {
            _error = Text("chat.error.unavailable");
        }
    }

    /// <summary>Reads the tenant status, the active connection and, when the local provider is allowed, the local state.</summary>
    private async Task LoadStatusAsync(Guid tenant, int generation, CancellationToken ct)
    {
        _statusLoaded = true;
        var status = await _client.GetTenantStatusAsync(tenant, ct);
        if (generation != _generation)
        {
            return;
        }

        _tenantStatus = status.IsSuccess ? status.Value : null;
        var connections = await _client.ListConnectionsAsync(ct);
        if (generation != _generation)
        {
            return;
        }

        _connection = connections.IsSuccess ? connections.Value?.FirstOrDefault(connection => connection.IsActive) : null;
        if (LocalAllowed)
        {
            await LoadLocalStatusAsync(tenant, generation, ct);
        }
        else
        {
            _local = null;
            _localFailed = false;
        }
    }

    /// <summary>
    /// Reads the local assistant's state. A failed call is kept apart from an unknown state: the line says it is unavailable and never shows a
    /// previous "ready" as if it were still true.
    /// </summary>
    private async Task LoadLocalStatusAsync(Guid tenant, int generation, CancellationToken ct)
    {
        var result = await _client.GetLocalStatusAsync(tenant, ct);
        if (generation != _generation)
        {
            return;
        }

        _localFailed = !result.IsSuccess || result.Value is null;
        _local = _localFailed ? null : result.Value;
    }

    private async Task LoadMessagesAsync(Guid tenant, Guid conversation, int generation, CancellationToken ct)
    {
        var page = await _client.ListMessagesAsync(tenant, conversation, ct: ct);
        if (generation != _generation)
        {
            return;
        }

        if (page.IsSuccess && page.Value is { } value)
        {
            Merge(value.Items);
        }
        else if (page.IsUnreachable)
        {
            _error = Text("chat.error.unavailable");
        }
    }

    /// <summary>Polls the messages every poll interval until the turn ends or the tenant changes; the server's appended messages are merged.</summary>
    private async Task PollWhileBusyAsync(Guid tenant, Guid conversation, int generation, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                await _options.Delay(_options.PollInterval, ct);
                if (generation != _generation)
                {
                    return;
                }

                // Only the messages created after the last one shown are asked for, as the server filters on that instant.
                var after = Messages.Count == 0 ? (DateTimeOffset?)null : Messages[^1].CreatedAt;
                var page = await _client.ListMessagesAsync(tenant, conversation, ct: ct, after: after);
                if (ct.IsCancellationRequested || generation != _generation)
                {
                    return;
                }

                if (page.IsSuccess && page.Value is { Items.Count: > 0 } value)
                {
                    Merge(value.Items);
                    Refresh();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The turn ended or the panel closed: the polling stops quietly.
        }
    }

    /// <summary>Polls the local state every local-status interval while the panel is open, the local provider is in use and it is not ready yet.</summary>
    private void UpdateStatusPolling()
    {
        var needed = _isOpen && _tenantId is not null && ShowsLocal && LocalAllowed && _local?.State != AiNames.LocalStates.Ready;
        if (!needed)
        {
            StopStatusPolling();
            return;
        }

        if (_statusPoll is { IsCompleted: false })
        {
            return;
        }

        _statusCts = new CancellationTokenSource();
        _statusPoll = PollLocalStatusAsync(_tenantId!.Value, _generation, _statusCts.Token);
    }

    private async Task PollLocalStatusAsync(Guid tenant, int generation, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                await _options.Delay(_options.LocalStatusInterval, ct);
                if (generation != _generation)
                {
                    return;
                }

                await LoadLocalStatusAsync(tenant, generation, ct);
                Refresh();
                if (_local?.State == AiNames.LocalStates.Ready)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The panel closed or the tenant changed: the polling stops quietly.
        }
    }

    private void StopStatusPolling()
    {
        _statusCts?.Cancel();
        _statusCts?.Dispose();
        _statusCts = null;
        _statusPoll = null;
    }

    /// <summary>Starts a conversation with the local assistant when the member chose it explicitly; otherwise the active connection is used.</summary>
    private Task<AiApiResult<AiConversationResponse>> CreateConversationAsync(Guid tenant, CancellationToken ct)
    {
        var provider = NewProvider;
        var explicitLocal = _options.LocalProviderId is { } local && provider == local;
        return _client.StartConversationAsync(tenant, explicitLocal ? provider : null, ct);
    }

    private void AdoptConversation(AiConversationResponse conversation)
    {
        Conversations.Insert(0, conversation);
        _loadedConversationId = conversation.Id;
        CurrentConversationId = conversation.Id;
        ClearMessages();
    }

    /// <summary>Adds the messages not shown yet, in the order they were created.</summary>
    private void Merge(IEnumerable<AiMessageResponse> incoming)
    {
        var added = new List<AiMessageResponse>();
        foreach (var message in incoming)
        {
            if (message.ConversationId == _loadedConversationId && _messageIds.Add(message.Id))
            {
                added.Add(message);
            }
        }

        if (added.Count == 0)
        {
            return;
        }

        var ordered = Messages.Concat(added).OrderBy(message => message.CreatedAt).ToList();
        Messages.Clear();
        foreach (var message in ordered)
        {
            Messages.Add(message);
        }
    }

    private void ClearMessages()
    {
        Messages.Clear();
        _messageIds.Clear();
    }

    private void ResetState()
    {
        Conversations.Clear();
        ClearMessages();
        _conversationsLoaded = false;
        _statusLoaded = false;
        _showHistory = false;
        CurrentConversationId = null;
        _loadedConversationId = null;
        _tenantStatus = null;
        _connection = null;
        _local = null;
        _localFailed = false;
        _selectedProvider = null;
        _draft = string.Empty;
        _error = null;
        _turnState = null;
        _turnNotice = null;
        _isBusy = false;
    }

    private string TurnStateText(string turnState) =>
        AiStatePresentation.TurnStateKey(turnState) is { } key ? Text(key) : string.Empty;

    protected override void Refresh()
    {
        base.Refresh();
        SendCommand.NotifyCanExecuteChanged();
        NewConversationCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
    }
}
