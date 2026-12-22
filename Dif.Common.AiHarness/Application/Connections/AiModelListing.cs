using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;
using FluentResults;
using Microsoft.Extensions.Logging;

namespace Dif.Common.AiHarness.Application.Connections;

/// <summary>
/// Reads the live model list of a provider with a key and caches it on a connection. Models denied by the optional catalog are removed. Use cases
/// that have a stored connection call <see cref="RefreshAsync"/>; a key being saved is listed with <see cref="ListAsync"/> before it is stored.
/// The key is decrypted for one call only and never logged.
/// </summary>
public sealed partial class AiModelListing(
    IEnumerable<IAiProviderAdapter> adapters,
    AiModelCatalog catalog,
    IAiSecretProtector protector,
    TimeProvider clock,
    ILogger<AiModelListing> logger)
{
    private readonly ILogger<AiModelListing> _logger = logger;

    /// <summary>Lists the models of a provider with the key. A provider failure is thrown as <see cref="AiProviderException"/>.</summary>
    public async Task<IReadOnlyList<string>> ListAsync(AiProviderId provider, string apiKey, CancellationToken cancellationToken)
    {
        var adapter = AiProviderAdapters.Find(adapters, provider);
        if (adapter is null)
        {
            LogNoAdapter(provider);
            throw new AiProviderException(AiProviderErrorKind.Other, AiServerTexts.Get("Connection.ProviderUnavailable"));
        }

        IReadOnlyList<string> models;
        try
        {
            models = await adapter.ListModelIdsAsync(apiKey, cancellationToken);
        }
        catch (AiProviderException exception)
        {
            LogListFailed(provider, exception.Kind, exception.Diagnostic ?? exception.Message);
            throw;
        }

        var kept = models
            .Where(modelId => !string.IsNullOrWhiteSpace(modelId) && catalog.IsAllowed(provider, modelId))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        LogListed(provider, models.Count, kept.Count);
        if (kept.Count == 0)
        {
            LogNoModelKept(provider);
        }

        return kept;
    }

    /// <summary>Reads the list with the stored key and caches it on the connection. The stored key is unprotected for this call only.</summary>
    public async Task<Result> RefreshAsync(AiProviderConnection connection, CancellationToken cancellationToken)
    {
        string apiKey;
        try
        {
            apiKey = protector.Unprotect(connection.KeyCiphertext);
        }
        catch (AiSecretUnreadableException)
        {
            return Result.Fail(new ValidationError(AiServerTexts.Get("Connection.KeyUnreadable"), "ApiKey"));
        }

        try
        {
            var models = await ListAsync(connection.Provider, apiKey, cancellationToken);
            connection.ReplaceListedModels(models, clock.GetUtcNow());
            return Result.Ok();
        }
        catch (AiProviderException exception)
        {
            return Result.Fail(AiProviderFailures.Map(exception, "ApiKey"));
        }
    }

    [LoggerMessage(EventId = 2901, Level = LogLevel.Information, Message = "AI {Provider}: the key lists {ListedCount} chat models, {KeptCount} kept after the catalog.")]
    private partial void LogListed(AiProviderId provider, int listedCount, int keptCount);

    [LoggerMessage(EventId = 2902, Level = LogLevel.Warning, Message = "AI {Provider}: no model is left for this key. Check the key's access to the provider API and the model catalog settings.")]
    private partial void LogNoModelKept(AiProviderId provider);

    [LoggerMessage(EventId = 2903, Level = LogLevel.Warning, Message = "AI {Provider}: listing the models failed with {ErrorKind}. Provider answer: {Diagnostic}")]
    private partial void LogListFailed(AiProviderId provider, AiProviderErrorKind errorKind, string diagnostic);

    [LoggerMessage(EventId = 2904, Level = LogLevel.Error, Message = "AI {Provider}: no adapter is registered on this environment.")]
    private partial void LogNoAdapter(AiProviderId provider);
}
