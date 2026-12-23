namespace Dif.Common.Emailing.Tests.Application.Server.ClearEmailServerOverride;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Server.ClearEmailServerOverride;

public class ClearEmailServerOverrideCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenCalled_ShouldDeleteOverrideAndReturnBaseline()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord();
        var sut = fixture.CreateClearEmailServerOverrideSut();

        // Act
        var result = await sut.HandleAsync(new ClearEmailServerOverrideCommand(), CancellationToken.None);
        var effective = await fixture.Provider.GetAsync(CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(fixture.Store.Deleted),
            () => Assert.Equal(EmailServerSource.Baseline, effective.Value.Source));
    }
}
