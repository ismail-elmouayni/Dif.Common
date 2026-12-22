using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;

namespace Dif.Common.AiHarness.Tests.Application;

/// <summary>Owns the page-size scenarios of the external channel: the schema and the description adapt to the profile.</summary>
public sealed class AiPagingFixture
{
    public static AiPagingProfile External() => new(10, 30);

    public static JsonObject ListSchema(int maximum) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["pageSize"] = new JsonObject { ["type"] = "integer", ["maximum"] = maximum, ["description"] = "Lines per page, 10 au plus." },
        },
    };
}
