using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Providers;

public enum AiChatRole
{
    User,
    Assistant,
}

/// <summary>A neutral chat message made of parts. Tool results travel in a user message, as every supported provider expects.</summary>
public sealed record AiChatMessage(AiChatRole Role, IReadOnlyList<AiPart> Parts);

/// <summary>A piece of a neutral chat message: text, a tool call requested by the model, or a tool result sent back.</summary>
public abstract record AiPart;

public sealed record AiTextPart(string Text) : AiPart;

/// <summary>
/// A tool call requested by the model. <see cref="Id"/> is synthesized by the adapter when the provider sends none. <see cref="ProviderMetadata"/> is
/// what the provider needs replayed with the call; the harness stores it and never reads it.
/// </summary>
public sealed record AiToolCallPart(string Id, string Name, string ArgumentsJson, string? ProviderMetadata = null) : AiPart;

/// <summary>The result of a tool call, already wrapped as untrusted data by the harness. <see cref="IsError"/> marks a refused or failed call.</summary>
public sealed record AiToolResultPart(string ToolCallId, string Name, string ResultJson, bool IsError = false) : AiPart
{
    /// <summary>The images shown with the result. Only an adapter that reports <see cref="IAiProviderAdapter.SupportsToolImages"/> receives any.</summary>
    public IReadOnlyList<AiImage> Images { get; init; } = [];
}

/// <summary>A tool the model may call. <see cref="InputSchema"/> is a JSON Schema object; the tenant is never part of it.</summary>
public sealed record AiToolDeclaration(string Name, string Description, JsonObject InputSchema);

/// <summary>One provider-neutral completion request. <see cref="Tools"/> holds only the tools the caller may use this turn.</summary>
public sealed record AiChatRequest(
    string ModelId,
    string SystemPrompt,
    IReadOnlyList<AiChatMessage> Messages,
    IReadOnlyList<AiToolDeclaration> Tools,
    int MaxOutputTokens);

/// <summary>
/// The neutral answer of one completion: its parts (text and tool calls) and its usage. <see cref="Truncated"/> is true when the provider stopped on
/// its output limit, so a tool call in the answer is incomplete and must not run.
/// </summary>
public sealed record AiChatResponse(IReadOnlyList<AiPart> Parts, AiUsage Usage, bool Truncated = false)
{
    public IReadOnlyList<AiToolCallPart> ToolCalls => Parts.OfType<AiToolCallPart>().ToList();

    public string Text => string.Concat(Parts.OfType<AiTextPart>().Select(part => part.Text));
}

/// <summary>Tokens reported by the provider for one completion.</summary>
public sealed record AiUsage(long InputTokens, long OutputTokens)
{
    public static AiUsage None { get; } = new(0, 0);

    public long Total => InputTokens + OutputTokens;
}

/// <summary>Why a provider call failed. Each kind maps to a connection status or to a safe message; there is never a fallback provider.</summary>
public enum AiProviderErrorKind
{
    Auth,
    ModelNotFound,
    RateLimited,
    Overloaded,
    Timeout,

    /// <summary>The prompt and history exceed the model's context window: the turn ends with a limit.</summary>
    ContextExceeded,
    Other,
}

/// <summary>
/// A failed provider call. The message is safe to show: it never contains the key or the provider's raw body. <see cref="Diagnostic"/> is for the
/// server log only, with every secret of the request masked.
/// </summary>
public sealed class AiProviderException(AiProviderErrorKind kind, string? message = null, string? diagnostic = null)
    : Exception(message ?? kind.ToString())
{
    public AiProviderErrorKind Kind { get; } = kind;

    /// <summary>Log-only detail of the failure (HTTP status, provider error text); never shown to the user. Null when there is none.</summary>
    public string? Diagnostic { get; } = diagnostic;
}
