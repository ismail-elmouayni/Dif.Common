using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>The web search of each provider on the wire: one search at most, the question alone, and the cited pages read back.</summary>
public sealed class WebSearchOnTheWireTests
{
    private static readonly AiWebSource _source = new("The shop", "https://shop.example/vest");

    private readonly ProviderReplayFixture _fixture = new();

    [Fact]
    public async Task Anthropic_ShouldAllowOneSearchAndReadTheAnswerWithItsSources()
    {
        var scenario = _fixture.Anthropic().Replying(200, """
            {"content":[
              {"type":"text","text":"I will search."},
              {"type":"server_tool_use","id":"s1","name":"web_search","input":{"query":"vest"}},
              {"type":"web_search_tool_result","tool_use_id":"s1","content":[{"type":"web_search_result","url":"https://shop.example/vest","title":"The shop"}]},
              {"type":"text","text":"It costs "},
              {"type":"text","text":"900 euros.","citations":[{"type":"web_search_result_location","url":"https://shop.example/vest","title":"The shop"}]}],
             "usage":{"input_tokens":100,"output_tokens":20},"stop_reason":"end_turn"}
            """);

        var answer = await scenario.SearchWebAsync("vest price");

        var body = JsonNode.Parse(Assert.Single(scenario.Requests).Body)!;
        var tool = Assert.Single(body["tools"]!.AsArray())!;
        Assert.Multiple(
            () => Assert.Equal(1, (int?)tool["max_uses"]),
            () => Assert.Equal("web_search_20250305", (string?)tool["type"]),
            () => Assert.Equal("vest price", (string?)Assert.Single(body["messages"]!.AsArray())!["content"]),
            () => Assert.Equal("It costs 900 euros.", answer.Text),
            () => Assert.Equal(_source, Assert.Single(answer.Sources)),
            () => Assert.Equal(120, answer.Usage.Total),
            () => Assert.False(answer.Failed));
    }

    [Fact]
    public async Task Anthropic_WhenSearchFails_ShouldReportIt()
    {
        var scenario = _fixture.Anthropic().Replying(200, """
            {"content":[{"type":"web_search_tool_result","tool_use_id":"s1","content":{"type":"web_search_tool_result_error","error_code":"unavailable"}},{"type":"text","text":"Sorry."}]}
            """);

        Assert.True((await scenario.SearchWebAsync("vest price")).Failed);
    }

    [Fact]
    public async Task OpenAi_ShouldAllowOneSearchAndReadTheAnswerWithItsSources()
    {
        var scenario = _fixture.OpenAi().Replying(200, """
            {"output":[
              {"type":"web_search_call","id":"w1","status":"completed"},
              {"type":"message","content":[{"type":"output_text","text":"It costs 900 euros.",
                "annotations":[{"type":"url_citation","url":"https://shop.example/vest","title":"The shop","start_index":0,"end_index":5}]}]}],
             "usage":{"input_tokens":100,"output_tokens":20}}
            """);

        var answer = await scenario.SearchWebAsync("vest price");

        var body = JsonNode.Parse(Assert.Single(scenario.Requests).Body)!;
        Assert.Multiple(
            () => Assert.Equal(1, (int?)body["max_tool_calls"]),
            () => Assert.Equal("web_search", (string?)Assert.Single(body["tools"]!.AsArray())!["type"]),
            () => Assert.Equal("vest price", (string?)body["input"]),
            () => Assert.False((bool?)body["store"]),
            () => Assert.Equal("It costs 900 euros.", answer.Text),
            () => Assert.Equal(_source, Assert.Single(answer.Sources)));
    }
}
