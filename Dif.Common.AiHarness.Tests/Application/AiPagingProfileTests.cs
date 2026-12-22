namespace Dif.Common.AiHarness.Tests.Application;

/// <summary>The external page-size profile adapts the cap of the schema and of the description together.</summary>
public sealed class AiPagingProfileTests
{
    [Fact]
    public void AdaptTextReplacesTheChatCapWithTheExternalCap()
    {
        var adapted = AiPagingFixture.External().AdaptText("Returns pages of up to 25 au plus lines; 10 au plus by default.");

        Assert.Multiple(
            () => Assert.Contains("30 au plus", adapted, StringComparison.Ordinal),
            () => Assert.DoesNotContain("25 au plus", adapted, StringComparison.Ordinal));
    }

    [Fact]
    public void AdaptSchemaFollowsTheProfileForTheChatCapOnly()
    {
        var adapted = AiPagingFixture.External().AdaptSchema(AiPagingFixture.ListSchema(maximum: 25));
        var fixedCap = AiPagingFixture.External().AdaptSchema(AiPagingFixture.ListSchema(maximum: 20));

        Assert.Multiple(
            () => Assert.Equal(30, adapted["properties"]!["pageSize"]!["maximum"]!.GetValue<int>()),
            () => Assert.Equal("Lines per page, 10 au plus.", adapted["properties"]!["pageSize"]!["description"]!.GetValue<string>()),
            () => Assert.Equal(20, fixedCap["properties"]!["pageSize"]!["maximum"]!.GetValue<int>()));
    }
}
