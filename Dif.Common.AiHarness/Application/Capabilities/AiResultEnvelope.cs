using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Common;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>A piece of data a synthesis could not provide, with how many items it concerns. The count is copied from the source service.</summary>
public sealed record AiMissingData(string Code, int Count);

/// <summary>
/// The envelope of the synthesis tools: <c>partial</c> and <c>missing</c> around the business data. <c>partial</c> is true exactly when something is
/// missing. Values are copied from the business services; the harness adds no arithmetic. The host adds its own metadata (period, currency) through
/// <paramref name="metadata"/>.
/// </summary>
public static class AiResultEnvelope
{
    public static JsonObject Create(JsonObject? metadata, IReadOnlyList<string> sources, IReadOnlyList<AiMissingData> missing, object data)
    {
        var envelope = metadata is null ? new JsonObject() : (JsonObject)metadata.DeepClone();
        envelope["sources"] = JsonSerializer.SerializeToNode(sources, AiJson.Options);
        envelope["partial"] = missing.Count > 0;
        envelope["missing"] = JsonSerializer.SerializeToNode(missing, AiJson.Options);
        envelope["data"] = JsonSerializer.SerializeToNode(data, AiJson.Options);
        return envelope;
    }
}
