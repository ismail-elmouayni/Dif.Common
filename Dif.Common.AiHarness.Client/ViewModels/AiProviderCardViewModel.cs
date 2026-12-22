using CommunityToolkit.Mvvm.Input;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The state and orchestration of one provider card: the four-step onboarding (consent, key, model and test, summary), the key field, the model
/// list with its refresh and test, the activation, and the deletion confirmation. One instance per provider. The API key is held only while the
/// member types it: a save takes it, and the field is cleared whatever the answer, so no key stays in the state after a save.
/// </summary>
public sealed class AiProviderCardViewModel : AiViewModelBase
{
    private readonly IAiHarnessClient _client;
    private readonly AiProviderOnboardingResponse _info;
    private AiConnectionResponse? _seenConnection;
    private bool _focusStep;
    private bool _focusConfirm;

    /// <summary>Creates the card for one provider. The connection is followed through <see cref="SyncConnectionAsync"/>.</summary>
    public AiProviderCardViewModel(IAiHarnessClient client, IAiTexts texts, AiProviderOnboardingResponse info, AiConnectionResponse? initialConnection)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(info);
        _client = client;
        _info = info;
        Connection = initialConnection;
        Consent = initialConnection?.ConsentedAt is not null;
        Step = AiStatePresentation.StartStep(initialConnection);
        SaveCommand = new AsyncRelayCommand(() => SaveKeyAsync(), () => !Busy);
    }

    /// <summary>Raised after a change the host must know about (save, test, activation, deletion): the connections are read again.</summary>
    public event Func<Task>? ConnectionChanged;

    /// <summary>The save command of the key step.</summary>
    public AsyncRelayCommand SaveCommand { get; }

    public string Provider => _info.Provider;

    public AiProviderOnboardingResponse Info => _info;

    public AiConnectionResponse? Connection { get; private set; }

    public AiConnectionModelsResponse? Models { get; private set; }

    public bool Expanded { get; private set; }

    /// <summary>The wizard step, 1 to 4.</summary>
    public int Step { get; private set; } = 1;

    /// <summary>The consent of step 1. Bound by the view.</summary>
    public bool Consent { get; set; }

    public string? ConsentError { get; private set; }

    /// <summary>The key typed so far, trimmed. Cleared after every save; the connection keeps only its hint.</summary>
    public string ApiKey { get; private set; } = string.Empty;

    public bool ShowKey { get; private set; }

    /// <summary>Non-blocking hint: the typed key does not start with the provider's prefix.</summary>
    public bool KeyWarning { get; private set; }

    public string? KeyError { get; private set; }

    public string? FormError { get; private set; }

    public string? ActionError { get; private set; }

    public string? Notice { get; private set; }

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

    public AiConnectionModelResponse? SelectedModel => Models is null || string.IsNullOrEmpty(Models.SelectedModelId)
        ? null
        : Models.Models.FirstOrDefault(model => model.Id == Models.SelectedModelId);

    public string? SelectedModelName => SelectedModel?.DisplayName ?? (string.IsNullOrEmpty(Connection?.ModelId) ? null : Connection.ModelId);

    public bool CanActivate => SelectedModel is { Compatibility: AiNames.Compatibilities.Compatible };

    public AiConnectionModelResponse? PickedModel => PickedModelId is null
        ? null
        : Models?.Models.FirstOrDefault(model => model.Id == PickedModelId);

    /// <summary>Activation acts on the stored selection, so the picked model must be that one (a test selects it) and compatible.</summary>
    public bool CanActivatePicked => CanActivate && PickedModel is not null && PickedModel.Id == Models?.SelectedModelId;

    /// <summary>The models, compatible first.</summary>
    public IReadOnlyList<AiConnectionModelResponse> OrderedModels =>
        (Models?.Models ?? []).OrderBy(model => AiStatePresentation.CompatibilityRank(model.Compatibility)).ToList();

    public string? RecommendedId => OrderedModels.FirstOrDefault(model => model.Compatibility == AiNames.Compatibilities.Compatible)?.Id;

    /// <summary>What the member must do before the activation, or null when the activation is possible.</summary>
    public string? ActivateHint
    {
        get
        {
            if (PickedModel is null)
            {
                return Models is not null && Models.Models.Count > 0 ? Text("provider.activate.chooseFirst") : null;
            }

            if (PickedModel.Compatibility == AiNames.Compatibilities.Incompatible)
            {
                return Text("provider.activate.incompatible");
            }

            return PickedModel.Compatibility == AiNames.Compatibilities.Compatible && CanActivatePicked
                ? null
                : Text("provider.activate.testFirst");
        }
    }

    public string StateLabel => Text(State.Key);

    public AiTone StateTone => State.Tone;

    public string SummaryText => Connection is null
        ? Text("provider.summary.none")
        : Format("provider.summary.connected", SelectedModelName ?? Text("provider.summary.noModelChosen"), Connection.KeyHint);

    public string ToggleLabel => Expanded
        ? Text("provider.toggle.collapse")
        : Connection is null ? Text("provider.toggle.connect") : Text("provider.toggle.manage");

    private (string Key, AiTone Tone) State => AiStatePresentation.ProviderState(Connection?.Status, SelectedModel?.Compatibility);

    /// <summary>Whether the step heading must take the focus after this render. Read once by the view.</summary>
    public bool TakeStepFocus()
    {
        var requested = _focusStep;
        _focusStep = false;
        return requested;
    }

    /// <summary>Whether the delete confirmation must take the focus after this render. Read once by the view.</summary>
    public bool TakeConfirmFocus()
    {
        var requested = _focusConfirm;
        _focusConfirm = false;
        return requested;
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
        if (Connection is null)
        {
            Models = null;
            Refresh();
            return;
        }

        if (Models is null)
        {
            await LoadModelsAsync(ct);
        }

        Refresh();
    }

    public async Task ToggleAsync(CancellationToken ct = default)
    {
        Expanded = !Expanded;
        if (Expanded && Step == 3 && Models is null)
        {
            await LoadModelsAsync(ct);
        }

        Refresh();
    }

    public void GoToConsentStep() => MoveTo(1);

    public void GoToKeyStep()
    {
        ApiKey = string.Empty;
        ShowKey = false;
        KeyWarning = false;
        KeyError = null;
        FormError = null;
        Notice = null;
        MoveTo(2);
    }

    public async Task GoToModelStepAsync(CancellationToken ct = default)
    {
        Notice = null;
        ActionError = null;
        MoveTo(3);
        if (Models is null)
        {
            await LoadModelsAsync(ct);
        }

        Refresh();
    }

    public void PickModel(string? value)
    {
        PickedModelId = string.IsNullOrEmpty(value) ? null : value;
        Result = null;
        Refresh();
    }

    /// <summary>Tests the picked model, when one is picked.</summary>
    public async Task TestPickedModelAsync(CancellationToken ct = default)
    {
        if (PickedModelId is { } modelId)
        {
            await TestModelAsync(modelId, ct);
        }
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
    /// Saves the key with the consent. On success the key leaves the state, the models are loaded and the card moves to the model step; on
    /// failure the key stays in the field so the member can retry.
    /// </summary>
    public async Task SaveKeyAsync(CancellationToken ct = default)
    {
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
            MoveTo(1);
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
                ApiKey = string.Empty;
                ShowKey = false;
                KeyWarning = false;
                Connection = saved;
                Models = null;
                Notice = Text("provider.key.saved");
                MoveTo(3);
                await LoadModelsAsync(ct);
                await RaiseConnectionChangedAsync();
            }
            else
            {
                ApplySaveErrors(result);
                if (ConsentError is not null)
                {
                    MoveTo(1);
                }
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    public async Task RefreshModelsAsync(CancellationToken ct = default)
    {
        Busy = true;
        ActionError = null;
        Refresh();
        try
        {
            var result = await _client.RefreshConnectionModelsAsync(_info.Provider, ct);
            if (result.IsSuccess)
            {
                Models = result.Value;
                ModelsError = null;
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

    public async Task ActivateAsync(CancellationToken ct = default)
    {
        Busy = true;
        ActionError = null;
        Result = null;
        Refresh();
        try
        {
            var result = await _client.ActivateConnectionAsync(_info.Provider, ct);
            if (result.IsSuccess && result.Value is { } active)
            {
                Connection = active;
                Notice = Text("provider.activate.done");
                MoveTo(4);
                await RaiseConnectionChangedAsync();
            }
            else
            {
                ActionError = Failure(result, "provider.activate.unavailable", "provider.activate.error");
            }
        }
        finally
        {
            Busy = false;
            Refresh();
        }
    }

    public void AskDelete()
    {
        ConfirmDelete = true;
        _focusConfirm = Expanded;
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
                ApiKey = string.Empty;
                ShowKey = false;
                Consent = false;
                ConsentError = null;
                ConfirmDelete = false;
                Result = null;
                Notice = Text("provider.delete.done");
                MoveTo(1);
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

    /// <summary>The note under a model in the list: when it was tested, or what the member must do next.</summary>
    public string ModelNote(AiConnectionModelResponse model) => model.Compatibility switch
    {
        AiNames.Compatibilities.Compatible when model.TestedAt is { } tested => Format("provider.model.testedOn", tested.ToString("d", System.Globalization.CultureInfo.CurrentUICulture)),
        AiNames.Compatibilities.Compatible => Text("provider.model.compatible"),
        AiNames.Compatibilities.Incompatible => Text("provider.model.incompatible"),
        _ => Text("provider.model.untested"),
    };

    private void MoveTo(int step)
    {
        Step = step;
        ConfirmDelete = false;
        _focusStep = Expanded;
        Refresh();
    }

    /// <summary>Keeps the picked model when it is still listed; otherwise starts from the stored selection, or from nothing.</summary>
    private void SyncPickedModel()
    {
        var listed = Models?.Models ?? [];
        if (PickedModelId is not null && listed.Any(model => model.Id == PickedModelId))
        {
            return;
        }

        var selected = Models?.SelectedModelId;
        PickedModelId = !string.IsNullOrEmpty(selected) && listed.Any(model => model.Id == selected) ? selected : null;
    }

    private void ApplySaveErrors(AiApiResult<AiConnectionResponse> result)
    {
        KeyError = FieldError(result.FieldErrors, "apiKey");
        ConsentError = FieldError(result.FieldErrors, "acceptDataSharing");
        var modelError = FieldError(result.FieldErrors, "modelId");
        var hasFieldError = KeyError is not null || ConsentError is not null;
        FormError = result.IsUnreachable
            ? Text("common.unavailable")
            : result.Message ?? modelError ?? (hasFieldError ? null : Text("provider.key.error"));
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

    /// <summary>Probes one model with no accounting or member data. The verdict is stored for that model; the connection follows the chosen one.</summary>
    private async Task TestModelAsync(string modelId, CancellationToken ct)
    {
        Busy = true;
        Testing = true;
        Result = null;
        ResultIsError = false;
        Refresh();
        try
        {
            var result = await _client.TestConnectionAsync(_info.Provider, modelId, ct);
            if (result.IsSuccess && result.Value is { } test)
            {
                var name = Models?.Models.FirstOrDefault(model => model.Id == modelId)?.DisplayName ?? modelId;
                ResultIsError = test.Compatibility != AiNames.Compatibilities.Compatible;
                Result = Format("provider.test.result", name, Text(AiStatePresentation.TestVerdictKey(test.Compatibility)), test.Message);
                await LoadModelsAsync(ct);
                await RaiseConnectionChangedAsync();
            }
            else
            {
                ResultIsError = true;
                Result = Failure(result, "provider.test.unavailable", "provider.test.error");
            }
        }
        finally
        {
            Busy = false;
            Testing = false;
            Refresh();
        }
    }

    private async Task RaiseConnectionChangedAsync()
    {
        if (ConnectionChanged is { } changed)
        {
            await changed();
        }
    }
}
