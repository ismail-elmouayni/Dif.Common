using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;
using Microsoft.Extensions.Logging;

namespace Dif.Common.AiHarness.Application.Connections.TestAiConnection;

/// <summary>
/// Verifies a connection for one model in three steps: the key lists the models (the cached list is refreshed), the model is among them, and a probe
/// asks it to call one harmless tool. The verdict is stored for that model; the selected model is the one that can be activated. A provider error is
/// mapped to the connection status, with no fallback to another provider.
/// </summary>
public sealed partial class TestAiConnectionCommandHandler(
    IAiHostContext host,
    IAiConnectionStore connections,
    IEnumerable<IAiProviderAdapter> adapters,
    AiModelListing listing,
    IAiSecretProtector protector,
    TimeProvider clock,
    ILogger<TestAiConnectionCommandHandler> logger) : ICommandHandler<TestAiConnectionCommand, AiConnectionTestResponse>
{
    private const string _probeToolName = "ping";
    private readonly ILogger<TestAiConnectionCommandHandler> _logger = logger;

    public async Task<Result<AiConnectionTestResponse>> HandleAsync(TestAiConnectionCommand command, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var connection = await connections.FindAsync(userId, command.Provider, cancellationToken);
        if (connection is null)
        {
            return Result.Fail<AiConnectionTestResponse>(AiConnectionFailures.ConnectionNotFound(command.Provider));
        }

        var requested = string.IsNullOrWhiteSpace(command.ModelId) ? null : command.ModelId.Trim();
        if (requested is null && connection.SelectedModelId.Length == 0)
        {
            return Result.Fail<AiConnectionTestResponse>(new ValidationError(AiServerTexts.Get("Connection.ChooseModel"), nameof(command.ModelId)));
        }

        var now = clock.GetUtcNow();
        string apiKey;
        try
        {
            apiKey = protector.Unprotect(connection.KeyCiphertext);
        }
        catch (AiSecretUnreadableException)
        {
            LogKeyUnreadable(command.Provider);
            return Record(connection, AiConnectionStatus.Revoked, null, now, AiServerTexts.Get("Connection.KeyUnreadable"));
        }

        try
        {
            var models = await listing.ListAsync(command.Provider, apiKey, cancellationToken);
            connection.ReplaceListedModels(models, now);

            if (requested is not null && requested != connection.SelectedModelId)
            {
                if (!models.Contains(requested, StringComparer.Ordinal))
                {
                    LogModelNotListed(command.Provider, requested);
                    return Result.Ok(new AiConnectionTestResponse(
                        AiConnectionStatus.ModelUnavailable.ToString(),
                        AiServerTexts.Get("Connection.ChosenModelNotWithKey"),
                        requested,
                        AiModelCompatibility.NotTested.ToString()));
                }

                connection.SelectModel(requested);
            }

            if (!models.Contains(connection.SelectedModelId, StringComparer.Ordinal))
            {
                LogModelNotListed(command.Provider, connection.SelectedModelId);
                return Record(connection, AiConnectionStatus.ModelUnavailable, null, now, AiServerTexts.Get("Connection.ChosenModelNotWithKey"));
            }

            var adapter = AiProviderAdapters.Find(adapters, command.Provider);
            if (adapter is null)
            {
                return Record(connection, AiConnectionStatus.ProviderError, null, now, AiServerTexts.Get("Connection.ProviderUnavailable"));
            }

            LogProbeStarted(command.Provider, connection.SelectedModelId);
            var probe = await adapter.CompleteAsync(apiKey, ProbeRequest(connection.SelectedModelId), cancellationToken);
            var supportsTools = probe.ToolCalls.Any(call => call.Name == _probeToolName);
            if (supportsTools)
            {
                LogProbeCompatible(command.Provider, connection.SelectedModelId);
            }
            else
            {
                LogProbeNoToolCall(command.Provider, connection.SelectedModelId, probe.ToolCalls.Count, probe.Truncated);
            }

            var message = supportsTools
                ? AiServerTexts.Get("Connection.TestSucceeded")
                : AiServerTexts.Get("Connection.TestNoTools");
            return Record(connection, AiConnectionStatus.Connected, supportsTools, now, message);
        }
        catch (AiProviderException exception)
        {
            LogProbeFailed(command.Provider, connection.SelectedModelId, exception.Kind, exception.Diagnostic ?? exception.Message);
            return exception.Kind switch
            {
                AiProviderErrorKind.Auth => Record(connection, AiConnectionStatus.Revoked, null, now, AiServerTexts.Get("Connection.KeyExpired")),
                AiProviderErrorKind.ModelNotFound => Record(connection, AiConnectionStatus.ModelUnavailable, null, now, AiServerTexts.Get("Connection.ChosenModelUnavailable")),
                AiProviderErrorKind.RateLimited => Record(connection, AiConnectionStatus.ProviderError, null, now, AiServerTexts.Get("Connection.QuotaExceeded")),
                _ => Record(connection, AiConnectionStatus.ProviderError, null, now, AiServerTexts.Get("Connection.ProviderError")),
            };
        }
    }

    private static AiChatRequest ProbeRequest(string modelId) => new(
        modelId,
        "Connection test. Call the ping tool with the value ok, and add nothing else.",
        [new AiChatMessage(AiChatRole.User, [new AiTextPart("ping")])],
        [new AiToolDeclaration(_probeToolName, "Test tool without data.", AiSchema.ForObject(AiSchemaField.Text("value", "Test value.", required: true)))],
        MaxOutputTokens: 64);

    /// <summary>Stores the outcome for the selected model and answers with that model and its stored verdict.</summary>
    private static Result<AiConnectionTestResponse> Record(
        AiProviderConnection connection,
        AiConnectionStatus status,
        bool? supportsTools,
        DateTimeOffset now,
        string message)
    {
        var recorded = supportsTools is null
            ? connection.RecordTestResult(status, null, now)
            : connection.RecordModelProbe(connection.SelectedModelId, supportsTools.Value, now);
        if (recorded.IsFailed)
        {
            return Result.Fail<AiConnectionTestResponse>(recorded.Errors);
        }

        var compatibility = connection.CompatibilityOf(connection.SelectedModelId).ToString();
        return Result.Ok(new AiConnectionTestResponse(status.ToString(), message, connection.SelectedModelId, compatibility));
    }

    [LoggerMessage(EventId = 2911, Level = LogLevel.Information, Message = "AI {Provider}: probing model {ModelId} with one tool call (no business data).")]
    private partial void LogProbeStarted(AiProviderId provider, string modelId);

    [LoggerMessage(EventId = 2912, Level = LogLevel.Information, Message = "AI {Provider}: model {ModelId} called the probe tool; it is compatible.")]
    private partial void LogProbeCompatible(AiProviderId provider, string modelId);

    [LoggerMessage(EventId = 2913, Level = LogLevel.Warning, Message = "AI {Provider}: model {ModelId} answered without calling the probe tool ({ToolCallCount} tool calls, truncated: {Truncated}); it is incompatible.")]
    private partial void LogProbeNoToolCall(AiProviderId provider, string modelId, int toolCallCount, bool truncated);

    [LoggerMessage(EventId = 2914, Level = LogLevel.Warning, Message = "AI {Provider}: probing model {ModelId} failed with {ErrorKind}. Provider answer: {Diagnostic}")]
    private partial void LogProbeFailed(AiProviderId provider, string modelId, AiProviderErrorKind errorKind, string diagnostic);

    [LoggerMessage(EventId = 2915, Level = LogLevel.Warning, Message = "AI {Provider}: model {ModelId} is not in the model list of this key.")]
    private partial void LogModelNotListed(AiProviderId provider, string modelId);

    [LoggerMessage(EventId = 2916, Level = LogLevel.Warning, Message = "AI {Provider}: the stored key cannot be read (protection key changed?); the user must enter it again.")]
    private partial void LogKeyUnreadable(AiProviderId provider);
}
