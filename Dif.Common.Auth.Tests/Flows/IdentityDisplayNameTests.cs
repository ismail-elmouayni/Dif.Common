namespace Dif.Common.Auth.Tests.Flows;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

[Collection(AuthenticationCollection.Name)]
public sealed class IdentityDisplayNameTests(AuthenticationFixture fixture)
{
    [Theory]
    [InlineData("  Camille Martin  ", "Camille Martin")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task SignIn_WhenProfileRequested_ShouldReturnRegisteredName(string? displayName, string? expected)
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var email = $"person-{Guid.NewGuid():N}@example.test";
        await fixture.RegisterConfirmedAccountAsync(browser, email, displayName);

        // Act
        var (code, verifier) = await AuthenticationFixture.AuthorizeAsync(browser, email, profile: true);
        var response = await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier);
        response.EnsureSuccessStatusCode();
        using var tokens = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var payload = AuthenticationFixture.ReadPayload(tokens.RootElement.GetProperty("id_token").GetString()!);

        // Assert
        Assert.Equal(expected, payload.TryGetProperty("name", out var name) ? name.GetString() : null);
    }

    [Fact]
    public async Task SignIn_WhenProfileNotRequested_ShouldNotExposeNameInIdentityToken()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var email = $"person-{Guid.NewGuid():N}@example.test";
        await fixture.RegisterConfirmedAccountAsync(browser, email, "Camille Martin");

        // Act
        var (code, verifier) = await AuthenticationFixture.AuthorizeAsync(browser, email);
        var response = await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier);
        response.EnsureSuccessStatusCode();
        using var tokens = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var payload = AuthenticationFixture.ReadPayload(tokens.RootElement.GetProperty("id_token").GetString()!);
        var accessPayload = AuthenticationFixture.ReadPayload(tokens.RootElement.GetProperty("access_token").GetString()!);

        // Assert
        Assert.Multiple(
            () => Assert.False(payload.TryGetProperty("name", out _)),
            () => Assert.False(accessPayload.TryGetProperty("name", out _)));
    }

    [Fact]
    public async Task Register_WhenDisplayNameExceedsLimit_ShouldRejectIt()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var request = new
        {
            Email = $"person-{Guid.NewGuid():N}@example.test",
            Password = AuthenticationFixture.Password,
            DisplayName = new string('A', 257),
        };

        // Act
        var response = await browser.PostAsJsonAsync("/auth/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
