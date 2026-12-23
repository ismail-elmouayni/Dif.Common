namespace Dif.Common.Emailing.Tests.Application.Server.GetEmailServer;

using Dif.Common.Emailing.Application.Server.GetEmailServer;
using Dif.Common.Emailing.Contracts;

public class GetEmailServerQueryHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenNoOverride_ShouldReportBaselineWithoutPassword()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateGetEmailServerSut();

        // Act
        var result = await sut.HandleAsync(new GetEmailServerQuery(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("baseline", result.Value.Source),
            () => Assert.False(result.Value.HasPassword),
            () => Assert.Equal("smtp.example.test", result.Value.Host));
    }

    [Fact]
    public async Task HandleAsync_WhenOverrideHasPassword_ShouldReportHasPasswordButNeverTheSecret()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("enc(super-secret)");
        var sut = fixture.CreateGetEmailServerSut();

        // Act
        var result = await sut.HandleAsync(new GetEmailServerQuery(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("override", result.Value.Source),
            () => Assert.True(result.Value.HasPassword),
            () => Assert.True(result.Value.AuthenticationEnabled),
            () => Assert.True(result.Value.HasUserName),
            () => Assert.DoesNotContain("super-secret", result.Value.ToString()),
            () => Assert.DoesNotContain(typeof(EmailServerResponse).GetProperties(), property => property.Name.Contains("Password", StringComparison.Ordinal) && property.Name != "HasPassword"));
    }
}
