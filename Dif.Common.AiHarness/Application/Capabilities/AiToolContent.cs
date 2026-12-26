using Dif.Common.AiHarness.Application.Providers;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// The result of a read capability that shows images to the model. <see cref="Value"/> is the usual result object; <see cref="Images"/> are sent as
/// images next to it. The images are visible during the turn of the call only: they are never stored and never sent again in a later turn.
/// </summary>
public sealed record AiToolContent(object Value, IReadOnlyList<AiImage> Images)
{
    /// <summary>The envelope field that says how many images a result came with. The images themselves are never in the envelope.</summary>
    public const string CountField = "images";
}
