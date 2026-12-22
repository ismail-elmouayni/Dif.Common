using System.Text.Json.Nodes;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// The state a confirmation is bound to: the object as the application reads it now (<see cref="State"/>), the lines and consequences shown to the
/// human, and the objects concerned. A different state at decision time refuses the action.
/// </summary>
public sealed record AiTargetSnapshot(
    JsonNode? State,
    IReadOnlyList<AiConfirmationLine> Lines,
    IReadOnlyList<string> Consequences,
    IReadOnlyList<Guid> TargetIds);
