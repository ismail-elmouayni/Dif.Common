using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>The result of a web search capability. The envelope of the result is flagged with <see cref="EnvelopeField"/>, so its sources can be shown to the user.</summary>
public sealed record AiWebSearchContent(string Answer, IReadOnlyList<AiWebSource> Sources, string Notice)
{
    /// <summary>The envelope field that marks a web search result. It is set by the harness only.</summary>
    public const string EnvelopeField = "web_search";
}
