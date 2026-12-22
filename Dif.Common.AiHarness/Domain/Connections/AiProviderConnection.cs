using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Connections;

/// <summary>
/// A user's personal connection to one provider (aggregate root). The API key lives only as ciphertext produced by the host protection
/// abstraction; this aggregate never holds the plaintext and exposes only a hint (the last four characters). A connection is usable only once it
/// is verified (<see cref="AiConnectionStatus.Connected"/>), its selected model is confirmed to call tools, the user consented to the data
/// transfer, and it is the active one. The provider model list is cached here with a probe verdict per model, so that the UI does not call the
/// provider on every view.
/// </summary>
public sealed class AiProviderConnection
{
    private const int _minimumKeyLength = 8;
    private const int _hintLength = 4;

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public AiProviderId Provider { get; private set; }

    /// <summary>The API key as ciphertext (never the plaintext).</summary>
    public string KeyCiphertext { get; private set; } = string.Empty;

    public string KeyHint { get; private set; } = string.Empty;

    /// <summary>The model used for turns; empty until the user chooses one from the provider list.</summary>
    public string SelectedModelId { get; private set; } = string.Empty;

    public AiConnectionStatus Status { get; private set; } = AiConnectionStatus.Connecting;

    public bool IsActive { get; private set; }

    /// <summary>Result of the tool-call probe for the selected model; null until a test ran.</summary>
    public bool? ModelSupportsTools { get; private set; }

    public DateTimeOffset? ConsentedAt { get; private set; }

    public DateTimeOffset? LastVerifiedAt { get; private set; }

    public int? MonthlyTokenBudget { get; private set; }

    /// <summary>When the provider model list was last read with this key; null until the first read.</summary>
    public DateTimeOffset? ModelsListedAt { get; private set; }

    /// <summary>The provider model list cached on the connection, each model with its last probe verdict.</summary>
    public List<AiListedModel> ListedModels { get; private set; } = [];

    // Parameterless constructor reserved for persistence materialization; use Create.
    private AiProviderConnection()
    {
    }

    /// <summary>True when the connection can run a turn: active, verified, tool-capable model and consent given.</summary>
    public bool IsUsable =>
        IsActive && Status == AiConnectionStatus.Connected && ModelSupportsTools == true && ConsentedAt is not null;

    /// <summary>The last four characters of the key, the only part shown back to the user. Fails on a key too short to hint safely.</summary>
    public static Result<string> KeyHintOf(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Trim().Length < _minimumKeyLength)
        {
            return Result.Fail<string>(AiErrors.InvalidKey());
        }

        var trimmed = apiKey.Trim();
        return Result.Ok(trimmed[^_hintLength..]);
    }

    /// <summary>
    /// Creates a connection with an encrypted key. The model may be empty: it is chosen once the provider list is known. The status starts as
    /// <see cref="AiConnectionStatus.Connecting"/> until tested.
    /// </summary>
    public static Result<AiProviderConnection> Create(
        Guid id,
        Guid userId,
        AiProviderId provider,
        string keyCiphertext,
        string keyHint,
        string? modelId,
        DateTimeOffset? consentedAt)
    {
        if (string.IsNullOrWhiteSpace(keyCiphertext) || string.IsNullOrWhiteSpace(keyHint))
        {
            return Result.Fail<AiProviderConnection>(AiErrors.InvalidKey());
        }

        return Result.Ok(new AiProviderConnection
        {
            Id = id,
            UserId = userId,
            Provider = provider,
            KeyCiphertext = keyCiphertext,
            KeyHint = keyHint,
            SelectedModelId = modelId ?? string.Empty,
            ConsentedAt = consentedAt,
        });
    }

    /// <summary>
    /// Replaces the key. The previous verification and the cached list (its verdicts belong to the previous key) no longer apply, so the list is
    /// read again and the connection must be tested again.
    /// </summary>
    public Result ReplaceKey(string keyCiphertext, string keyHint)
    {
        if (string.IsNullOrWhiteSpace(keyCiphertext) || string.IsNullOrWhiteSpace(keyHint))
        {
            return Result.Fail(AiErrors.InvalidKey());
        }

        KeyCiphertext = keyCiphertext;
        KeyHint = keyHint;
        ResetVerification();
        ListedModels = [];
        ModelsListedAt = null;
        return Result.Ok();
    }

    /// <summary>
    /// Selects another model. A model with a stored probe verdict restores that verdict for the same key; any other model has not been probed yet,
    /// so the verification is reset.
    /// </summary>
    public Result SelectModel(string modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return Result.Fail(AiErrors.InvalidModel());
        }

        if (modelId == SelectedModelId)
        {
            return Result.Ok();
        }

        SelectedModelId = modelId;
        var known = ListedModels.FirstOrDefault(model => model.ModelId == modelId);
        if (known is null || known.Compatibility == AiModelCompatibility.NotTested)
        {
            ResetVerification();
            return Result.Ok();
        }

        Status = AiConnectionStatus.Connected;
        ModelSupportsTools = known.Compatibility == AiModelCompatibility.Compatible;
        LastVerifiedAt = known.TestedAt;
        return Result.Ok();
    }

    /// <summary>
    /// Stores the provider model list read with the current key. Verdicts of models still listed are kept, new models start untested, and models
    /// no longer listed are dropped.
    /// </summary>
    public void ReplaceListedModels(IEnumerable<string> modelIds, DateTimeOffset now)
    {
        var previous = ListedModels;
        ListedModels = modelIds
            .Distinct(StringComparer.Ordinal)
            .Select(modelId => previous.FirstOrDefault(model => model.ModelId == modelId) ?? AiListedModel.Create(modelId))
            .ToList();
        ModelsListedAt = now;
    }

    /// <summary>The stored verdict of a model; <see cref="AiModelCompatibility.NotTested"/> when it was never probed.</summary>
    public AiModelCompatibility CompatibilityOf(string modelId) =>
        ListedModels.FirstOrDefault(model => model.ModelId == modelId)?.Compatibility ?? AiModelCompatibility.NotTested;

    /// <summary>
    /// Stores the probe verdict of a model. When it is the selected model, the connection status follows the verdict, so that only a compatible
    /// selected model can be activated.
    /// </summary>
    public Result RecordModelProbe(string modelId, bool supportsTools, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return Result.Fail(AiErrors.InvalidModel());
        }

        var entry = ListedModels.FirstOrDefault(model => model.ModelId == modelId);
        if (entry is null)
        {
            entry = AiListedModel.Create(modelId);
            ListedModels.Add(entry);
        }

        entry.RecordProbe(supportsTools, now);
        return modelId == SelectedModelId
            ? RecordTestResult(AiConnectionStatus.Connected, supportsTools, now)
            : Result.Ok();
    }

    /// <summary>
    /// Stores the outcome of a connection test for the selected model. A tool-call verdict is only meaningful for an established connection, so
    /// it is refused otherwise.
    /// </summary>
    public Result RecordTestResult(AiConnectionStatus status, bool? supportsTools, DateTimeOffset now)
    {
        if (supportsTools is not null && status != AiConnectionStatus.Connected)
        {
            return Result.Fail(AiErrors.VerificationResultInvalid());
        }

        Status = status;
        ModelSupportsTools = supportsTools;
        LastVerifiedAt = now;
        return Result.Ok();
    }

    /// <summary>
    /// Marks the key as no longer accepted by the provider (expired or revoked). The connection cannot run turns until the key is replaced and
    /// tested again; it is no longer active.
    /// </summary>
    public void MarkRevoked(DateTimeOffset now)
    {
        Status = AiConnectionStatus.Revoked;
        ModelSupportsTools = null;
        LastVerifiedAt = now;
        IsActive = false;
    }

    /// <summary>Records the consent to send data to this provider. The first consent is kept; it is asked again for another provider.</summary>
    public void GiveConsent(DateTimeOffset now) => ConsentedAt ??= now;

    public Result SetMonthlyBudget(int? budget)
    {
        if (budget is <= 0)
        {
            return Result.Fail(AiErrors.InvalidBudget());
        }

        MonthlyTokenBudget = budget;
        return Result.Ok();
    }

    /// <summary>Makes this connection the active one. Requires a selected model whose probe confirmed tool calls, and consent.</summary>
    public Result Activate()
    {
        if (Status != AiConnectionStatus.Connected || ModelSupportsTools != true)
        {
            return Result.Fail(AiErrors.NotVerified());
        }

        if (ConsentedAt is null)
        {
            return Result.Fail(AiErrors.ConsentRequired());
        }

        IsActive = true;
        return Result.Ok();
    }

    public void Deactivate() => IsActive = false;

    private void ResetVerification()
    {
        Status = AiConnectionStatus.Connecting;
        ModelSupportsTools = null;
        LastVerifiedAt = null;
    }
}
