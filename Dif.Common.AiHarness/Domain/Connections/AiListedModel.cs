using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Domain.Connections;

/// <summary>
/// One model of the provider list cached on a connection, with its last probe verdict. Stored as an owned element of the connection, so the
/// list is read without calling the provider on every page view.
/// </summary>
public sealed class AiListedModel
{
    public string ModelId { get; private set; } = string.Empty;

    public AiModelCompatibility Compatibility { get; private set; } = AiModelCompatibility.NotTested;

    public DateTimeOffset? TestedAt { get; private set; }

    // Parameterless constructor reserved for persistence materialization.
    private AiListedModel()
    {
    }

    internal static AiListedModel Create(string modelId) => new() { ModelId = modelId };

    internal void RecordProbe(bool supportsTools, DateTimeOffset now)
    {
        Compatibility = supportsTools ? AiModelCompatibility.Compatible : AiModelCompatibility.Incompatible;
        TestedAt = now;
    }
}
