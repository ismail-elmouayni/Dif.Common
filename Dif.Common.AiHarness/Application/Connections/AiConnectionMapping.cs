using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Connections;

/// <summary>Maps the connection aggregates and the provider catalog to their Contracts. A key, its ciphertext and its hash never leave this mapping.</summary>
public static class AiConnectionMapping
{
    public static AiConnectionResponse ToResponse(AiProviderConnection connection, long tokensThisMonth) =>
        new(
            connection.Provider.Value,
            connection.KeyHint,
            connection.SelectedModelId,
            connection.Status.ToString(),
            connection.IsActive,
            connection.ModelSupportsTools,
            connection.ConsentedAt,
            connection.LastVerifiedAt,
            connection.MonthlyTokenBudget,
            tokensThisMonth);

    /// <summary>The cached provider list of a connection, with labels from the optional catalog and models denied since they were read removed.</summary>
    public static AiConnectionModelsResponse ToModelsResponse(AiProviderConnection connection, AiModelCatalog catalog) =>
        new(
            connection.Provider.Value,
            connection.SelectedModelId,
            connection.ModelsListedAt,
            connection.ListedModels
                .Where(model => catalog.IsAllowed(connection.Provider, model.ModelId))
                .Select(model => new AiConnectionModelResponse(
                    model.ModelId,
                    catalog.DisplayNameOf(connection.Provider, model.ModelId),
                    model.Compatibility.ToString(),
                    model.TestedAt))
                .ToList());

    public static AiModelResponse ToResponse(AiCatalogModel model, AiProviderAuthMode authMode) =>
        new(
            model.Provider.Value,
            model.ModelId,
            model.DisplayName,
            model.Compatible,
            model.Provisional,
            authMode.ToString());

    public static AiProviderOnboardingResponse ToResponse(AiProviderOnboarding onboarding) =>
        new(onboarding.Provider.Value, onboarding.DisplayName, onboarding.KeyPageUrl, onboarding.KeyPrefixHint, onboarding.BillingNotice);

}
