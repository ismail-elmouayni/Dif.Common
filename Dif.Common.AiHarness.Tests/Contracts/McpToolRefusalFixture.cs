using System.Text.Json;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Tests.Contracts;

public sealed class McpToolRefusalFixture
{
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public McpToolRefusalScenario RefusalWhoCanGrant(McpWhoCanGrant whoCanGrant) => new(whoCanGrant);

    public static string Serialize(McpToolRefusal refusal) => JsonSerializer.Serialize(refusal, _options);

    public static McpToolRefusal Deserialize(string json) =>
        JsonSerializer.Deserialize<McpToolRefusal>(json, _options)
        ?? throw new InvalidOperationException("The refusal JSON was null.");
}

public sealed class McpToolRefusalScenario(McpWhoCanGrant whoCanGrant)
{
    public McpToolRefusal Build() => new(
        Code: McpRefusalCodes.MemberRightMissing,
        Capability: new McpRefusalCapability("list_items", "Reading", "Read"),
        MissingAuthorization: "reading",
        WhoCanGrant: whoCanGrant,
        Link: "https://example.test/policy",
        Message: "Missing right.");
}
