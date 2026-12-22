namespace Dif.Common.AiHarness.Contracts;

/// <summary>
/// The caller's connection to one provider. Never carries the API key: only its last four characters.
/// <see cref="Status"/> carries the <see cref="AiNames.ConnectionStatuses"/> name; <see cref="ModelSupportsTools"/> is null until the probe ran.
/// </summary>
public sealed record AiConnectionResponse(
    string Provider,
    string KeyHint,
    string ModelId,
    string Status,
    bool IsActive,
    bool? ModelSupportsTools,
    DateTimeOffset? ConsentedAt,
    DateTimeOffset? LastVerifiedAt,
    int? MonthlyTokenBudget,
    long TokensThisMonth);

/// <summary>
/// Outcome of a connection test. <see cref="Status"/> is an <see cref="AiNames.ConnectionStatuses"/> name;
/// <see cref="Message"/> is a short safe summary. <see cref="ModelId"/> and <see cref="Compatibility"/> are null when no probe ran.
/// </summary>
public sealed record AiConnectionTestResponse(
    string Status,
    string Message,
    string? ModelId = null,
    string? Compatibility = null);

/// <summary>One model of the provider list for the caller's key. <see cref="Compatibility"/> is an <see cref="AiNames.Compatibilities"/> value.</summary>
public sealed record AiConnectionModelResponse(string Id, string DisplayName, string Compatibility, DateTimeOffset? TestedAt);

/// <summary>The provider model list cached for the caller's connection. Never carries the key.</summary>
public sealed record AiConnectionModelsResponse(
    string Provider,
    string SelectedModelId,
    DateTimeOffset? ListedAt,
    IReadOnlyList<AiConnectionModelResponse> Models);

/// <summary>
/// Saves a provider connection. <see cref="ApiKey"/> is write-only and optional when only the model changes. <see cref="AcceptDataSharing"/> must be
/// true when no consent is stored yet for this provider.
/// </summary>
public sealed record SaveAiConnectionRequest(string? ApiKey, string? ModelId, int? MonthlyTokenBudget, bool AcceptDataSharing)
{
    /// <summary>The key is never printed, even when a request is logged.</summary>
    public override string ToString() =>
        $"SaveAiConnectionRequest {{ ApiKey = {(ApiKey is null ? "<absent>" : "<redacted>")}, ModelId = {ModelId}, MonthlyTokenBudget = {MonthlyTokenBudget}, AcceptDataSharing = {AcceptDataSharing} }}";
}

/// <summary>Guided onboarding of one provider. <see cref="KeyPageUrl"/> is the official page where the user creates a key.</summary>
public sealed record AiProviderOnboardingResponse(
    string Provider,
    string DisplayName,
    string KeyPageUrl,
    string KeyPrefixHint,
    string BillingNotice);

/// <summary>One model of a provider catalog. <see cref="AuthMode"/> is <c>"UserApiKey"</c> or <c>"PlatformManaged"</c>.</summary>
public sealed record AiModelResponse(
    string Provider,
    string ModelId,
    string DisplayName,
    bool Compatible,
    bool Provisional = false,
    string AuthMode = "UserApiKey");
