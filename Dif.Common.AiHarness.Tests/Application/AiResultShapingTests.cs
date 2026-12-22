using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiResultShapingTests
{
    [Fact]
    public void ForPaged_WhenMoreRowsExist_ShouldMarkTruncatedWithNextCursor_AC2_2()
    {
        // Arrange
        var page = new AiPagedResponse<string>(["a", "b"], 5, 1, 2);

        // Act
        var shaped = AiResultShaping.ForPaged(page);

        // Assert
        Assert.Multiple(
            () => Assert.True(shaped["truncated"]!.GetValue<bool>()),
            () => Assert.Equal("2", shaped["nextCursor"]!.GetValue<string>()),
            () => Assert.Equal(2, shaped["returned"]!.GetValue<int>()));
    }

    [Fact]
    public void ForPaged_WhenLastPage_ShouldNotBeTruncated()
    {
        // Arrange
        var page = new AiPagedResponse<string>(["a"], 3, 3, 1);

        // Act
        var shaped = AiResultShaping.ForPaged(page);

        // Assert
        Assert.Multiple(
            () => Assert.False(shaped["truncated"]!.GetValue<bool>()),
            () => Assert.Null(shaped["nextCursor"]));
    }

    [Fact]
    public void AdaptSchema_WhenChatCapDeclared_ShouldFollowExternalProfile()
    {
        // Arrange
        var schema = AiSchema.ForObject(AiSchemaField.Whole("pageSize", "Page size", 1, 25));

        // Act
        var adapted = new AiPagingProfile(10, 50).AdaptSchema(schema);

        // Assert
        Assert.Equal(50, adapted["properties"]!["pageSize"]!["maximum"]!.GetValue<int>());
    }
}
