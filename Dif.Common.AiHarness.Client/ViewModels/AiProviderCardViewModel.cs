using CommunityToolkit.Mvvm.Input;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>The step open under a provider: none, the key with its consent, or the model.</summary>
public enum AiProviderStep
{
    None,
    Key,
    Model,
}

/// <summary>
/// The state and orchestration of one provider: the key step (key and consent, saved together), the model step (list, refresh, and one action that
/// tests an untested model before it is used) and the deletion confirmation. One instance per provider. The API key is held only while the member
/// types it: an accepted save and the closing of the step both clear it, so no key stays in the state.
/// </summary>
public sealed class AiProviderCardViewModel : AiViewModelBase
{
    private readonly IAiHarnessClient _client;
    private readonly AiProviderOnboardingResponse _info;
    private AiConnectionResponse? _seenConnection;

    /// <summary>Creates the card for one provider. The connection is followed through <see cref="SyncConnectionAsync"/>.</summary>
    public AiProviderCardViewModel(IAiHarnessClient client, IAiTexts texts, AiProviderOnboardingResponse info, AiConnectionResponse? initialConnection)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(info);
        _client = client;
        _info = info;
        Connection = initialConnection;
        Consent = HasStoredConsent;
        SaveCommand = new AsyncRelayCommand(() => SaveKeyAsync(), () => !Busy);
    }

    /// <summary>Raised after a change the host must know about (save, use of a model, deletion): the connections are read again.</summary>
    public event Func<Task>? ConnectionChanged;

    /// <summary>The save command of the key step.</summary>
    public AsyncRelayCommand SaveCommand { get; }

    public string Provider => _info.Provider;

    public AiProviderOnboardingResponse Info => _info;

    public AiConnectionResponse? Connection { get; private set; }

    public AiConnectionModelsResponse? Models { get; private set; }

    /// <summary>The step open under the provider.</summary>
    public AiProviderStep Step { get; private set; } = AiProviderStep.None;

    /// <summary>The consent of the key step. Bound by the view; starts from the stored consent.</summary>
    public bool Consent { get; set; }

    /// <summary>When the member gave the stored consent, or null when none is stored.</summary>
    public DateTimeOffset? ConsentedAt => Connection?.ConsentedAt;

    public string? ConsentError { get; private set; }

    /// <summary>The key typed so far, trimmed. Cleared by an accepted save and by the closing of the step; the connection keeps only its hint.</summary>
    public string ApiKey { get; private set; } = string.Empty;

    public bool ShowKey { get; private set; }

    /// <summary>Non-blocking hint: the typed key does not start with the provider's prefix.</summary>
    public bool KeyWarning { get; private set; }

    public string? KeyError { get; private set; }

    public string? FormError { get; private set; }

    /// <summary>The error of an activation, a refresh or a deletion, shown next to the action.</summary>
    public string? ActionError { get; private set; }

    /// <summary>The result of a save or a deletion, announced by the page.</summary>
    public string? Notice { get; private set; }

    /// <summary>The result line of the model step: the verdict of a test, or the refresh of the list.</summary>
    public string? Result { get; private set; }

    public bool ResultIsError { get; private set; }

    public bool Busy { get; private set; }

    public bool ModelsLoading { get; private set; }

    public string? ModelsError { get; private set; }

    public bool ConfirmDelete { get; private set; }

    /// <summary>True while the probe of one model runs.</summary>
    public bool Testing { get; private set; }

    /// <summary>The model picked in the list; null until one is picked.</summary>
    public string? PickedModelId { get; private set; }

    /// <summary>True for the provider the assistant uses by default.</summary>
    public bool IsActive => Connection is { IsActive: true };

    /// <summary>True when the active connection can serve the assistant: verified, with a model that uses the tools, and consented.</summary>
    public bool IsUsable => Connection is
    {
        IsActive: true,
        Status: AiNames.ConnectionStatuses.Connected,
        ModelSupportsTools: true,
        ConsentedAt: not null,
    };

    /// <summary>The stored model of the connection, or null when none is chosen or it is no longer listed.</summary>
    public AiConnectionModelResponse? SelectedModel => SelectedModelId is null
        ? null
        : Models?.Models.FirstOrDefault(model => model.Id == SelectedModelId);

    public string? SelectedModelName => SelectedModel?.DisplayName ?? SelectedModelId;

    public AiConnectionModelResponse? PickedModel => PickedModelId is null
        ? null
        : Models?.Models.FirstOrDefault(model => model.Id == PickedModelId);

    /// <summary>Whether the picked model can be used: one is picked, it is not known as incompatible, and nothing runs.</summary>
    public bool CanUse => !Busy && PickedModel is { } picked && picked.Compatibility != AiNames.Compatibilities.Incompatible;

    /// <summary>The models, compatible first.</summary>
    public IReadOnlyList<AiConnectionModelResponse> OrderedModels =>
        (Models?.Models ?? []).OrderBy(model => AiStatePresentation.CompatibilityRank(model.Compatibility)).ToList();

    public string? RecommendedId => OrderedModels.FirstOrDefault(model => model.Compatibility == AiNames.Compatibilities.Compatible)?.Id;

    public string StateLabel => Text(State.Key);

    public AiTone StateTone => State.Tone;

    private string? SelectedModelId => !string.IsNullOrEmpty(Connection?.ModelId)
        ? Connection.ModelId
        : string.IsNullOrEmpty(Models?.SelectedModelId) ? null : Models.SelectedModelId;

    private bool HasStoredConsent => Connection?.ConsentedAt is not null;

    private (string Key, AiTone Tone) State
    {
        get
        {
            if (IsUsable)
            {
                return ("provider.used", AiTone.Success);
            }

            // The server keeps "connecting" until a model is tested. It is a check in progress only while something runs here.
            var status = Connection?.Status == AiNames.ConnectionStatuses.Connecting && !Busy ? string.Empty : Connection?.Status;
            var compatibility = Connection?.ModelSupportsTools == false ? AiNames.Compatibilities.Incompatible : SelectedModel?.Compatibility;
            return AiStatePresentation.ProviderState(status, compatibility);
        }
    }

    /// <summary>Follows the connection the host passes in. A new connection reloads the models when the card needs them.</summary>
    public async Task SyncConnectionAsync(AiConnectionResponse? connection, CancellationToken ct = default)
    {
        if (ReferenceEquals(connection, _seenConnection))
        {
            return;
        }

        _seenConnection = connection;
        Connection = connection;
        if (Step == AiProviderStep.None)
        {
            Consent = HasStoredConsent;
        }

        if (Connection is null)
        {
            Models = null;
            PickedModelId = null;
        }
        else if (Models is null)
        {
            await LoadModelsAsync(ct);
        }

        Refresh();
    }

    /// <summary>Opens the key step with an empty key and the stored consent.</summary>
    public void OpenKey()
    {
        ClearStep();
        Step = AiProviderStep.Key;
        Refresh();
    }

    /// <summary>Opens the model step on the stored model, else on the recommended one. Reads the list when it is not known yet.</summary>
    public async Task OpenModelAsync(CancellationToken ct = default)
    {
        ClearStep();
        Step = AiProviderStep.Model;
        PickedModelId = null;
        SyncPickedModel();
        Refresh();
        if (Models is null)
        {
            await LoadModelsAsync(ct);
        }
    }

    /// <summary>Opens the step a connected provider calls for: the key when it was refused, else the model.</summary>
    public Task OpenManageAsync(CancellationToken ct = default)
    {
        if (Connection?.Status == AiNames.ConnectionStatuses.Revoked)
        {
            OpenKey();
            return Task.CompletedTask;
        }

        return OpenModelAsync(ct);
    }

    /// <summary>Closes the open step. The typed key and the messages of the step are cleared.</summary>
    public void Close()
    {
        ClearStep();
        PickedModelId = null;
        Step = AiProviderStep.None;
        Refresh();
    }

    public void PickModel(string? value)
    {
        PickedModelId = string.IsNullOrEmpty(value) ? null : value;
        Result = null;
        ActionError = null;
        Refresh();
    }

    public void ToggleShowKey()
    {
        ShowKey = !ShowKey;
        Refresh();
    }

    /// <summary>Takes the typed key: trimmed, its error cleared, the prefix hint re-evaluated.</summary>
    public void OnKeyInput(string? raw)
    {
        ApiKey = (raw ?? string.Empty).Trim();
        KeyError = null;
        KeyWarning = KeyLooksWrong(ApiKey);
        Refresh();
    }

    /// <summary>
    /// Saves the key with the consent. On success the key leaves the state, the models are loaded and the model step opens; on failure the key
    /// stays in the field so the member can retry.
    /// </summary>
    public async Task SaveKeyAsync(CancellationToken ct = default)
    {
        if (Busy)
        {
            return;
        }

        KeyError = null;
        FormError = null;
        ConsentError = null;
        var key = ApiKey.Trim();
        if (key.Length == 0)
        {
            KeyError = Text("provider.key.empty");
            Refresh();
            return;
        }

        if (!Consent)
        {
            ConsentError = Text("provider.consent.error");
            Refresh();
            return;
        }

        Busy = true;
        Refresh();
        try
        {
            var request = new SaveAiConnectionRequest(key, null, Connection?.MonthlyTokenBudget, Consent);
            var result = await _client.SaveConnectionAsync(_info.Provider, request, ct);
            if (result.IsSuccess && result.Value is { } saved)
            {
                // The key leaves the state only once the provider has accepted it; a failed save keeps it so the member can retry.
                Connection = saved;
                ClearStep();
                Models = null;
                PickedModelId = null;
                Notice = Text("provider.key.saved");
                Step = AiProviderStep.Model;
                await LoadModelsAsync(ct);
                await RaiseConnectionChangedAsync();
            }
            else
            {
                ApplySaveErrors(result);
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    /// <summary>Reads the list from the provider again. The picked model is kept when it is still listed.</summary>
    public async Task RefreshModelsAsync(CancellationToken ct = default)
    {
        if (Busy || ModelsLoading)
        {
            return;
        }

        Busy = true;
        ActionError = null;
        Result = null;
        Refresh();
        try
        {
            var result = await _client.RefreshConnectionModelsAsync(_info.Provider, ct);
            if (result.IsSuccess)
            {
                Models = result.Value;
                ModelsError = null;
                ResultIsError = false;
                Result = Text("provider.models.refreshed");
                SyncPickedModel();
            }
            else
            {
                ActionError = Failure(result, "provider.models.refreshUnavailable", "provider.models.refreshError");
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    /// <summary>
    /// Makes the picked model the one the assistant uses. A compatible model is selected and activated without a new test; an untested one, or one
    /// whose connection is in error, is tested first and activated only when the test succeeds. When it does not, the previous compatible model is
    /// put back (the server selects the tested model before the verdict). The stored state is read again whatever the outcome.
    /// </summary>
    /// <returns>True when the provider is active with the picked model; the step is then closed.</returns>
    public async Task<bool> UseModelAsync(CancellationToken ct = default)
    {
        if (!CanUse || PickedModel is not { } picked)
        {
            return false;
        }

        var known = picked.Compatibility == AiNames.Compatibilities.Compatible;
        var previous = SelectedModel is { Compatibility: AiNames.Compatibilities.Compatible } selected && selected.Id != picked.Id ? selected : null;
        Busy = true;
        ActionError = null;
        Result = null;
        ResultIsError = false;
        Refresh();
        try
        {
            var ready = false;
            var lost = false;
            if (!known || await SelectAsync(picked.Id, ct))
            {
                // The server refuses to activate a connection in error, even with a compatible model: only a test clears the error.
                ready = (known && IsConnectedTo(picked.Id)) || await ProbeAsync(picked, ct);
                lost = !ready && previous is not null && !await RestoreAsync(previous, ct);
            }

            var active = ready && await ActivateAsync(ct);
            PickedModelId = null;
            await LoadModelsAsync(ct);
            if (active)
            {
                ClearStep();
                Step = AiProviderStep.None;
            }

            var beforeReload = Connection;
            await RaiseConnectionChangedAsync();
            var reloaded = !ReferenceEquals(beforeReload, Connection);
            if (lost && !(reloaded && IsConnectedTo(previous!.Id)))
            {
                // The state is the stored one, so it is read with nothing running here.
                Busy = false;
                ActionError = reloaded
                    ? Format("provider.restore.error", previous!.DisplayName, StateLabel)
                    : Format("provider.restore.unknown", previous!.DisplayName);
            }

            return active;
        }
        finally
        {
            Busy = false;
            Testing = false;
            Refresh();
        }
    }

    /// <summary>Another provider became the active one: the server keeps only one.</summary>
    internal void Deactivate()
    {
        if (Connection is { IsActive: true } active)
        {
            Connection = active with { IsActive = false };
            Refresh();
        }
    }

    public void AskDelete()
    {
        ConfirmDelete = true;
        Refresh();
    }

    public void CancelDelete()
    {
        ConfirmDelete = false;
        Refresh();
    }

    /// <summary>Deletes the connection after the member confirmed it. The key is cleared with it.</summary>
    public async Task DeleteAsync(CancellationToken ct = default)
    {
        Busy = true;
        ActionError = null;
        Refresh();
        try
        {
            var result = await _client.DeleteConnectionAsync(_info.Provider, ct);
            if (result.IsSuccess)
            {
                Connection = null;
                Models = null;
                PickedModelId = null;
                ClearStep();
                Step = AiProviderStep.None;
                Notice = Text("provider.delete.done");
                await RaiseConnectionChangedAsync();
            }
            else
            {
                ConfirmDelete = false;
                ActionError = Failure(result, "provider.delete.unavailable", "provider.delete.error");
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    /// <summary>Non-blocking hint: a key that does not start with the provider's prefix is still sent to the provider.</summary>
    private bool KeyLooksWrong(string key) =>
        !string.IsNullOrEmpty(_info.KeyPrefixHint) && key.Length >= _info.KeyPrefixHint.Length && !key.StartsWith(_info.KeyPrefixHint, StringComparison.Ordinal);

    protected override void Refresh()
    {
        base.Refresh();
        SaveCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Clears what belongs to one opening of a step: the typed key, the unsaved consent, the errors and the messages.</summary>
    private void ClearStep()
    {
        ApiKey = string.Empty;
        ShowKey = false;
        KeyWarning = false;
        KeyError = null;
        ConsentError = null;
        FormError = null;
        ActionError = null;
        Notice = null;
        Result = null;
        ResultIsError = false;
        ConfirmDelete = false;
        Consent = HasStoredConsent;
    }

    /// <summary>
    /// Keeps the picked model when it is still listed and usable; otherwise takes the stored selection, else the recommended model, else none.
    /// </summary>
    private void SyncPickedModel()
    {
        if (IsPickable(PickedModelId))
        {
            return;
        }

        PickedModelId = IsPickable(SelectedModelId) ? SelectedModelId : RecommendedId;
    }

    private bool IsPickable(string? modelId) =>
        !string.IsNullOrEmpty(modelId)
        && (Models?.Models ?? []).Any(model => model.Id == modelId && model.Compatibility != AiNames.Compatibilities.Incompatible);

    private void ApplySaveErrors(AiApiResult<AiConnectionResponse> result)
    {
        KeyError = FieldError(result.FieldErrors, "apiKey");
        ConsentError = FieldError(result.FieldErrors, "acceptDataSharing");
        var modelError = FieldError(result.FieldErrors, "modelId");
        var hasFieldError = KeyError is not null || ConsentError is not null;
        FormError = result.IsUnreachable
            ? Text("common.unavailable")
            : result.Message ?? modelError ?? (hasFieldError ? null : Text("provider.key.error"));
        if (FormError == KeyError || FormError == ConsentError)
        {
            FormError = null;
        }
    }

    private async Task LoadModelsAsync(CancellationToken ct)
    {
        ModelsLoading = true;
        ModelsError = null;
        Refresh();
        try
        {
            var result = await _client.GetConnectionModelsAsync(_info.Provider, ct);
            if (result.IsSuccess)
            {
                Models = result.Value;
                SyncPickedModel();
            }
            else
            {
                ModelsError = Failure(result, "provider.models.unavailable", "provider.models.error");
            }
        }
        finally
        {
            ModelsLoading = false;
            Refresh();
        }
    }

    /// <summary>True when the connection is verified with this model.</summary>
    private bool IsConnectedTo(string modelId) =>
        Connection is { Status: AiNames.ConnectionStatuses.Connected } connection && connection.ModelId == modelId;

    /// <summary>Selects a model that already has a compatible verdict: the server restores the verdict, so no test runs.</summary>
    private async Task<bool> SelectAsync(string modelId, CancellationToken ct)
    {
        if (modelId == SelectedModelId)
        {
            return true;
        }

        var result = await SaveSelectionAsync(modelId, ct);
        if (result.IsSuccess)
        {
            return true;
        }

        ActionError = Failure(result, "provider.activate.unavailable", "provider.activate.error");
        return false;
    }

    /// <summary>Probes one model with no accounting or member data. True when it can be used; otherwise the result line says why.</summary>
    private async Task<bool> ProbeAsync(AiConnectionModelResponse model, CancellationToken ct)
    {
        var result = await TestAsync(model.Id, ct);
        if (IsPassed(result))
        {
            return true;
        }

        // A provider in error answers with the verdict of an earlier test: this one was not run.
        ResultIsError = true;
        Result = result.IsSuccess && result.Value is { } test
            ? Format(
                "provider.test.result",
                model.DisplayName,
                Text(AiStatePresentation.TestVerdictKey(test.Status == AiNames.ConnectionStatuses.Connected ? test.Compatibility : null)),
                test.Message)
            : Failure(result, "provider.test.unavailable", "provider.test.error");
        return false;
    }

    /// <summary>
    /// Puts the previous compatible model back after a failed test. Selecting it is not enough when the failed test left its connection in error, or
    /// when the selection fails: it is then tested, once. True when it can be used again.
    /// </summary>
    private async Task<bool> RestoreAsync(AiConnectionModelResponse previous, CancellationToken ct)
    {
        var saved = await SaveSelectionAsync(previous.Id, ct);
        return (saved.IsSuccess && IsConnectedTo(previous.Id)) || IsPassed(await TestAsync(previous.Id, ct));
    }

    private async Task<AiApiResult<AiConnectionTestResponse>> TestAsync(string modelId, CancellationToken ct)
    {
        Testing = true;
        Refresh();
        var result = await _client.TestConnectionAsync(_info.Provider, modelId, ct);
        Testing = false;
        return result;
    }

    /// <summary>A test succeeds when the provider answered (connected) and the model is compatible: the verdict alone can be an earlier one.</summary>
    private static bool IsPassed(AiApiResult<AiConnectionTestResponse> result) => result is
    {
        IsSuccess: true,
        Value: { Status: AiNames.ConnectionStatuses.Connected, Compatibility: AiNames.Compatibilities.Compatible },
    };

    /// <summary>Changes the stored model without a key. The consent sent is the stored one: this call never gives a consent.</summary>
    private async Task<AiApiResult<AiConnectionResponse>> SaveSelectionAsync(string modelId, CancellationToken ct)
    {
        var request = new SaveAiConnectionRequest(null, modelId, Connection?.MonthlyTokenBudget, HasStoredConsent);
        var result = await _client.SaveConnectionAsync(_info.Provider, request, ct);
        if (result.IsSuccess && result.Value is { } saved)
        {
            Connection = saved;
        }

        return result;
    }

    private async Task<bool> ActivateAsync(CancellationToken ct)
    {
        var result = await _client.ActivateConnectionAsync(_info.Provider, ct);
        if (result.IsSuccess && result.Value is { } active)
        {
            Connection = active;
            return true;
        }

        ActionError = Failure(result, "provider.activate.unavailable", "provider.activate.error");
        return false;
    }

    private async Task RaiseConnectionChangedAsync()
    {
        if (ConnectionChanged is { } changed)
        {
            await changed();
        }
    }
}
