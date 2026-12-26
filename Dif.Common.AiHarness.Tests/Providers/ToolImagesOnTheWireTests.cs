using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Mcp;
using ModelContextProtocol.Protocol;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>The images of a tool result in the wire format of each provider and of the external MCP server.</summary>
public sealed class ToolImagesOnTheWireTests
{
    private const string _base64 = "/9j/4A==";

    private readonly ProviderReplayFixture _fixture = new();

    [Fact]
    public async Task Anthropic_ShouldSendTheImageInsideTheToolResult()
    {
        var content = (await BodyOf(_fixture.Anthropic()))["messages"]![2]!["content"]![0]!["content"]!;

        Assert.Multiple(
            () => Assert.Equal("text", (string?)content[0]!["type"]),
            () => Assert.Equal("image/jpeg", (string?)content[1]!["source"]!["media_type"]),
            () => Assert.Equal(_base64, (string?)content[1]!["source"]!["data"]));
    }

    [Fact]
    public async Task OpenAi_ShouldSendTheImageInsideTheFunctionOutput()
    {
        var output = (await BodyOf(_fixture.OpenAi()))["input"]!.AsArray().Single(item => (string?)item!["type"] == "function_call_output")!["output"]!;

        Assert.Multiple(
            () => Assert.Equal("input_text", (string?)output[0]!["type"]),
            () => Assert.Equal("input_image", (string?)output[1]!["type"]),
            () => Assert.Equal($"data:image/jpeg;base64,{_base64}", (string?)output[1]!["image_url"]));
    }

    [Fact]
    public async Task Gemini_ShouldSendTheImageAfterTheFunctionResponse()
    {
        var parts = (await BodyOf(_fixture.Gemini()))["contents"]![2]!["parts"]!;

        Assert.Multiple(
            () => Assert.NotNull(parts[0]!["functionResponse"]),
            () => Assert.Equal("image/jpeg", (string?)parts[2]!["inlineData"]!["mimeType"]),
            () => Assert.Equal(_base64, (string?)parts[2]!["inlineData"]!["data"]));
    }

    [Fact]
    public void Mcp_ShouldSendTheImageAsAnImageBlock()
    {
        var outcome = McpToolOutcome.Success("{}") with { Images = [AiImage.TryCreate([0xFF, 0xD8, 0xFF, 0xE0])!] };

        var result = AiMcpToolMapping.ToCallResult(outcome);

        var image = Assert.IsType<ImageContentBlock>(result.Content[1]);
        Assert.Equal("image/jpeg", image.MimeType);
    }

    private static async Task<JsonNode> BodyOf(ProviderReplayScenario scenario)
    {
        await scenario.CompleteWithToolImageAsync();
        return JsonNode.Parse(Assert.Single(scenario.Requests).Body)!;
    }
}
