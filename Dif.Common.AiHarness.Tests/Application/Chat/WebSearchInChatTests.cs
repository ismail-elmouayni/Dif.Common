using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Conversations;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

/// <summary>The web search of a chat turn: once per user message, with the question alone, and never a result without a source.</summary>
public class WebSearchInChatTests
{
    private const string _question = """{"question":"wool vest price new"}""";

    private readonly AiChatFixture _fixture = new();

    [Fact]
    public async Task SendAsync_WhenSearching_ShouldSendTheQuestionAloneAndKeepTheSources()
    {
        var scenario = _fixture.Chat().WithConversation().WithWebSearch().WithReply(ScriptedChatAdapter.ToolCall("search_web", _question));

        await scenario.SendAsync("my secret context, look up the price");

        var stored = (await scenario.ListMessagesAsync()).Value.Items;
        var sources = stored.Single(message => message.Kind == AiNames.MessageKinds.ToolResult).Sources;
        Assert.Multiple(
            () => Assert.Equal("wool vest price new", Assert.Single(scenario.Adapter.Searches).Question),
            () => Assert.Contains("900 euros", Assert.Single(scenario.Adapter.ResultsOf(1)).ResultJson, StringComparison.Ordinal),
            () => Assert.Equal(new AiWebSource("The shop", "https://shop.example/vest"), Assert.Single(sources!)),
            () => Assert.All(stored.Where(message => message.Kind != AiNames.MessageKinds.ToolResult), message => Assert.Null(message.Sources)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_WhenSecondSearchInTheSameMessage_ShouldRefuseItEvenAfterAFailure(bool firstFails)
    {
        var scenario = _fixture.Chat().WithConversation()
            .WithWebSearch(() => firstFails ? throw new AiProviderException(AiProviderErrorKind.Overloaded) : AiChatFixture.Found())
            .WithReply(new AiChatResponse([new AiToolCallPart("call-1", "search_web", _question), new AiToolCallPart("call-2", "search_web", _question)], AiUsage.None))
            .WithReply(ScriptedChatAdapter.ToolCall("search_web", _question, id: "call-3"));

        await scenario.SendAsync("look it up");

        var searchesOfFirstMessage = scenario.Adapter.Searches.Count;
        var results = scenario.Adapter.ResultsOf(2);
        scenario.WithReply(ScriptedChatAdapter.ToolCall("search_web", _question, id: "call-4"));
        await scenario.SendAsync("look up something else");
        Assert.Multiple(
            () => Assert.Equal(1, searchesOfFirstMessage),
            () => Assert.All(results.Skip(1), result => Assert.Contains("already used", result.ResultJson, StringComparison.Ordinal)),
            () => Assert.Equal(2, scenario.Adapter.Searches.Count));
    }

    [Theory]
    [InlineData("vest of jane@example.com")]
    [InlineData("vest 06 12 34 56 78")]
    [InlineData("vest +33612345678")]
    public async Task SendAsync_WhenQuestionHoldsContactData_ShouldNotSendIt(string question)
    {
        var scenario = _fixture.Chat().WithConversation().WithWebSearch()
            .WithReply(ScriptedChatAdapter.ToolCall("search_web", $$"""{"question":"{{question}}"}"""));

        await scenario.SendAsync("look it up");

        Assert.Multiple(
            () => Assert.Empty(scenario.Adapter.Searches),
            () => Assert.True(Assert.Single(scenario.Adapter.ResultsOf(1)).IsError));
    }

    [Fact]
    public async Task SendAsync_WhenQuestionHoldsAProductReference_ShouldSearch()
    {
        var scenario = _fixture.Chat().WithConversation().WithWebSearch()
            .WithReply(ScriptedChatAdapter.ToolCall("search_web", """{"question":"Gucci 625678 9022 vest 2024"}"""));

        await scenario.SendAsync("look it up");

        Assert.Single(scenario.Adapter.Searches);
    }

    public static TheoryData<Func<AiWebSearchAnswer>> NoResult => new()
    {
        () => throw new AiProviderException(AiProviderErrorKind.Other),
        () => throw new OperationCanceledException(),
        () => AiChatFixture.Found() with { Failed = true },
        () => AiChatFixture.Found() with { Sources = [] },
        () => AiChatFixture.Found("javascript:alert(1)"),
    };

    [Theory]
    [MemberData(nameof(NoResult))]
    public async Task SendAsync_WhenSearchGivesNoSourcedAnswer_ShouldGiveNothingToPresent(Func<AiWebSearchAnswer> outcome)
    {
        var scenario = _fixture.Chat().WithConversation().WithWebSearch(outcome).WithReply(ScriptedChatAdapter.ToolCall("search_web", _question));

        var turn = await scenario.SendAsync("look it up");

        var result = Assert.Single(scenario.Adapter.ResultsOf(1));
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Completed, turn.Value.TurnState),
            () => Assert.True(result.IsError),
            () => Assert.Contains("do not invent", result.ResultJson, StringComparison.Ordinal),
            () => Assert.DoesNotContain("900 euros", result.ResultJson, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SendAsync_WhenProviderCannotSearchOrPolicyAsksToConfirm_ShouldNeitherOfferNorRunTheTool(bool confirmed)
    {
        var scenario = _fixture.Chat().WithConversation().WithWebSearch().WithReply(ScriptedChatAdapter.ToolCall("search_web", _question));
        _ = confirmed ? scenario.WithReadingConfirmed() : scenario.WithProviderWithoutWebSearch();

        await scenario.SendAsync("look it up");

        Assert.Multiple(
            () => Assert.DoesNotContain(scenario.Adapter.Requests[0].Tools, tool => tool.Name == "search_web"),
            () => Assert.Empty(scenario.Adapter.Searches),
            () => Assert.Contains("refused", Assert.Single(scenario.Adapter.ResultsOf(1)).ResultJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenBudgetIsSet_ShouldCountTheTokensOfTheSearch()
    {
        var scenario = _fixture.Chat().WithConversation().WithBudget(100_000, 0).WithWebSearch().WithReply(ScriptedChatAdapter.ToolCall("search_web", _question));

        await scenario.SendAsync("look it up");

        var usage = await scenario.Connections.FindUsageAsync(scenario.UserId, AiTokenUsage.MonthOf(AiChatFixture.Now), CancellationToken.None);
        Assert.Equal(127, usage!.Tokens);
    }
}
