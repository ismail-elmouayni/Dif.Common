using Dif.Common.AiHarness.Application.Providers;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The tools a model may see and call during one turn. <see cref="ListToolsAsync"/> returns only the permitted set; <see cref="CallAsync"/> runs one
/// call through the common executor. Disposing the session ends the turn's access: a later call fails.
/// </summary>
public interface IAiToolSession : IAsyncDisposable
{
    Task<IReadOnlyList<AiToolDeclaration>> ListToolsAsync(CancellationToken cancellationToken);

    Task<AiToolResult> CallAsync(AiToolCallPart toolCall, CancellationToken cancellationToken);

    /// <summary>The steps of the session, for the turn diagnostics. No arguments or results.</summary>
    AiToolSessionTrace Trace { get; }

    /// <summary>
    /// True once nothing of the session is still running after it was disposed. A session whose server is still executing a call reports false, and
    /// the turn must not persist anything through that state.
    /// </summary>
    bool IsQuiescent => true;
}
