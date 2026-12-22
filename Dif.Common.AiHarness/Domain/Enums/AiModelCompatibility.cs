namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>
/// Tool-calling compatibility of one model for a connection, stored only from the tool-call probe. A pre-flag in the configuration never sets
/// it: <see cref="Compatible"/> means that the probe received a structured tool call.
/// </summary>
public enum AiModelCompatibility
{
    NotTested,
    Compatible,
    Incompatible,
}
