using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.SaveAiConnection;

/// <summary>
/// Creates or updates the caller's connection. A new key is listed with the provider first: a key the provider refuses, or a quota or outage, stores
/// nothing. The key is then protected with <see cref="IAiSecretProtector"/>, only its hint is kept on the entity, and the model list is cached. A model
/// change alone reads the list again with the stored key. A new key or a new model resets the verification.
/// </summary>
public sealed class SaveAiConnectionCommandHandler(
    IAiHostContext host,
    AiProviderCatalog providers,
    AiModelCatalog catalog,
    IAiConnectionStore connections,
    AiModelListing listing,
    IAiSecretProtector protector,
    TimeProvider clock) : ICommandHandler<SaveAiConnectionCommand, AiConnectionResponse>
{
    public async Task<Result<AiConnectionResponse>> HandleAsync(SaveAiConnectionCommand command, CancellationToken cancellationToken)
    {
        // The registration is checked first: the authentication mode of an undeclared provider is not known.
        if (!providers.TryGet(command.Provider, out var descriptor))
        {
            return Result.Fail<AiConnectionResponse>(AiConnectionFailures.UnknownProvider());
        }

        // An external MCP client authenticates with its own subscription through OAuth: no key is ever stored for it.
        if (descriptor.AuthMode == AiProviderAuthMode.ExternalClient)
        {
            return Result.Fail<AiConnectionResponse>(new ValidationError(
                AiServerTexts.Get("Connection.NoApiKeyProvider"),
                nameof(command.Provider)));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var modelId = string.IsNullOrWhiteSpace(command.ModelId) ? null : command.ModelId.Trim();
        if (modelId is not null && !catalog.IsAllowed(command.Provider, modelId))
        {
            return Result.Fail<AiConnectionResponse>(new ValidationError(AiServerTexts.Get("Connection.ModelNotForProvider"), nameof(command.ModelId)));
        }

        var existing = await connections.FindAsync(userId, command.Provider, cancellationToken);
        var now = clock.GetUtcNow();
        if (existing?.ConsentedAt is null && !command.AcceptDataSharing)
        {
            return Result.Fail<AiConnectionResponse>(new ValidationError(AiServerTexts.Get("Connection.ConsentRequired"), nameof(command.AcceptDataSharing)));
        }

        var keyGiven = !string.IsNullOrEmpty(command.ApiKey);
        if (!keyGiven && existing is null)
        {
            return Result.Fail<AiConnectionResponse>(new ValidationError(AiServerTexts.Get("Connection.KeyRequired"), nameof(command.ApiKey)));
        }

        var connection = keyGiven
            ? await SaveWithKeyAsync(command, modelId, userId, existing, now, cancellationToken)
            : await ChangeModelAsync(modelId, existing!, cancellationToken);
        if (connection.IsFailed)
        {
            return Result.Fail<AiConnectionResponse>(connection.Errors);
        }

        if (existing?.ConsentedAt is null)
        {
            connection.Value.GiveConsent(now);
        }

        var budget = connection.Value.SetMonthlyBudget(command.MonthlyTokenBudget);
        if (budget.IsFailed)
        {
            return Result.Fail<AiConnectionResponse>(budget.Errors);
        }

        var usage = await connections.FindUsageAsync(userId, AiTokenUsage.MonthOf(now), cancellationToken);
        return Result.Ok(AiConnectionMapping.ToResponse(connection.Value, usage?.Tokens ?? 0));
    }

    private async Task<Result<AiProviderConnection>> SaveWithKeyAsync(
        SaveAiConnectionCommand command,
        string? modelId,
        Guid userId,
        AiProviderConnection? existing,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var key = AiApiKeyRules.Normalize(command.ApiKey);
        if (key.IsFailed)
        {
            return Result.Fail<AiProviderConnection>(key.Errors);
        }

        var hint = AiProviderConnection.KeyHintOf(key.Value);
        if (hint.IsFailed)
        {
            return Result.Fail<AiProviderConnection>(new ValidationError(AiServerTexts.Get("Connection.KeyTooShort"), nameof(command.ApiKey)));
        }

        IReadOnlyList<string> models;
        try
        {
            models = await listing.ListAsync(command.Provider, key.Value, cancellationToken);
        }
        catch (AiProviderException exception)
        {
            return Result.Fail<AiProviderConnection>(AiProviderFailures.Map(exception, nameof(command.ApiKey)));
        }

        if (modelId is not null && !models.Contains(modelId, StringComparer.Ordinal))
        {
            return Result.Fail<AiProviderConnection>(new ValidationError(AiServerTexts.Get("Connection.ModelNotWithKey"), nameof(command.ModelId)));
        }

        var ciphertext = protector.Protect(key.Value);
        AiProviderConnection connection;
        if (existing is null)
        {
            var created = AiProviderConnection.Create(Guid.NewGuid(), userId, command.Provider, ciphertext, hint.Value, modelId, consentedAt: null);
            if (created.IsFailed)
            {
                return Result.Fail<AiProviderConnection>(created.Errors);
            }

            connection = created.Value;
            connections.Add(connection);
        }
        else
        {
            connection = existing;
            var replaced = connection.ReplaceKey(ciphertext, hint.Value);
            if (replaced.IsFailed)
            {
                return Result.Fail<AiProviderConnection>(replaced.Errors);
            }

            if (modelId is not null)
            {
                connection.SelectModel(modelId);
            }
        }

        connection.ReplaceListedModels(models, now);
        return Result.Ok(connection);
    }

    private async Task<Result<AiProviderConnection>> ChangeModelAsync(
        string? modelId,
        AiProviderConnection existing,
        CancellationToken cancellationToken)
    {
        if (modelId is null)
        {
            return Result.Ok(existing);
        }

        var refreshed = await listing.RefreshAsync(existing, cancellationToken);
        if (refreshed.IsFailed)
        {
            return Result.Fail<AiProviderConnection>(refreshed.Errors);
        }

        if (!existing.ListedModels.Any(model => model.ModelId == modelId))
        {
            return Result.Fail<AiProviderConnection>(new ValidationError(AiServerTexts.Get("Connection.ModelNotWithKey"), nameof(SaveAiConnectionCommand.ModelId)));
        }

        existing.SelectModel(modelId);
        return Result.Ok(existing);
    }
}
