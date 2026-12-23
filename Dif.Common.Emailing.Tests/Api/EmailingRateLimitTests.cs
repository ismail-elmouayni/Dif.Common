namespace Dif.Common.Emailing.Tests.Api;

using System.Net;

/// <summary>The limit per client address: the window answers 429 once its budget is used.</summary>
public class EmailingRateLimitTests(EmailingRateLimitFixture fixture) : IClassFixture<EmailingRateLimitFixture>
{
    [Fact]
    public async Task EmailingRoutes_WhenEleventhCallInAMinute_ShouldReturnTooManyRequests()
    {
        // Arrange
        var client = fixture.CreateClient();
        var statuses = new List<HttpStatusCode>();

        // Act
        for (var attempt = 0; attempt < 11; attempt++)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/emailing/templates");
            request.Headers.Add(TestAuthenticationHandler.SubjectHeader, "admin-1");
            request.Headers.Add(TestAuthenticationHandler.OperatorHeader, "true");
            statuses.Add((await client.SendAsync(request)).StatusCode);
        }

        // Assert
        Assert.Multiple(
            () => Assert.All(statuses.Take(10), status => Assert.Equal(HttpStatusCode.OK, status)),
            () => Assert.Equal(HttpStatusCode.TooManyRequests, statuses[10]));
    }
}
