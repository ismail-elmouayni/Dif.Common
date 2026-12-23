namespace Dif.Common.Emailing.Tests.Api;

using System.Net;

/// <summary>The test API is disabled: its routes do not exist, so every call is a 404.</summary>
public class EmailingApiDisabledTests(EmailingApiDisabledFixture fixture) : IClassFixture<EmailingApiDisabledFixture>
{
    [Fact]
    public async Task EmailingRoutes_WhenTestApiDisabled_ShouldNotBeMapped()
    {
        // Arrange
        var client = fixture.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/emailing/templates");
        request.Headers.Add(TestAuthenticationHandler.SubjectHeader, "admin-1");
        request.Headers.Add(TestAuthenticationHandler.OperatorHeader, "true");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
