using Dif.Common.AiHarness.Domain.Local;

namespace Dif.Common.AiHarness.Tests.Domain;

public class LocalModelRefTests
{
    private readonly LocalModelRefFixture _fixture = new();

    [Fact]
    public void Parse_WhenWellFormed_ShouldSplitIdRevisionAndQuantization_AC3_5()
    {
        // Act
        var result = _fixture.Parse("local-model@1.2/q4");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("local-model", result.Value.Id),
            () => Assert.Equal("1.2", result.Value.Revision),
            () => Assert.Equal("q4", result.Value.Quantization),
            () => Assert.Equal("local-model@1.2/q4", result.Value.ToString()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-separators")]
    [InlineData("id@rev")]
    [InlineData("id@rev/q4/extra")]
    public void Parse_WhenMalformed_ShouldFail_AC3_5(string value)
    {
        // Act
        var result = _fixture.Parse(value);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Create_WhenReferenceTooLong_ShouldFail_AC3_5()
    {
        // Arrange
        var longId = new string('a', LocalModelRef.MaxLength);

        // Act
        var result = _fixture.Create(longId, "1", "q4");

        // Assert
        Assert.True(result.IsFailed);
    }
}
