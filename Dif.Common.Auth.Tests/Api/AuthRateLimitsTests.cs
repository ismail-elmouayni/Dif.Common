namespace Dif.Common.Auth.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using Dif.Common.Auth.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>The budget of each anonymous route, and which routes share one.</summary>
public class AuthRateLimitsTests
{
    private const string _address = "192.0.2.10";

    [Theory]
    [InlineData("POST", "/auth/password-reset/request", "reset-request:" + _address, 5)]
    [InlineData("POST", "/AUTH/PASSWORD-RESET/REQUEST", "reset-request:" + _address, 5)]
    [InlineData("POST", "/auth/password-reset/confirm", "reset-confirm:" + _address, 10)]
    [InlineData("POST", "/auth/register", _address, 20)]
    [InlineData("GET", "/auth/register", _address, 20)]
    [InlineData("POST", "/auth/confirm-email", _address, 20)]
    [InlineData("POST", "/auth/password-reset", _address, 20)]
    [InlineData("POST", "/connect/token", _address, 20)]
    [InlineData("POST", "/Identity/Login", _address, 20)]
    public void Partition_WhenRouteIsLimited_ShouldKeepItsKeyAndBudget(string method, string path, string expectedKey, int expectedPermits)
    {
        // Act
        var partition = PartitionOf(method, path);

        // Assert
        Assert.NotNull(partition);
        using var limiter = partition.Value.Factory(partition.Value.PartitionKey);
        Assert.Multiple(
            () => Assert.Equal(expectedKey, partition.Value.PartitionKey),
            () => Assert.Equal(expectedPermits, limiter.GetStatistics()?.CurrentAvailablePermits));
    }

    [Theory]
    [InlineData("GET", "/Identity/Login")]
    [InlineData("POST", "/auth/change-password")]
    [InlineData("POST", "/auth/sign-out")]
    [InlineData("GET", "/connect/authorize")]
    [InlineData("POST", "/connect/logout")]
    [InlineData("POST", "/connect/revoke")]
    [InlineData("GET", "/.well-known/openid-configuration")]
    [InlineData("GET", "/other")]
    public void Partition_WhenRouteIsNotLimited_ShouldBeAbsent(string method, string path)
    {
        Assert.Null(PartitionOf(method, path));
    }

    [Fact]
    public async Task ResetRequest_WhenSixthRequestInAMinute_ShouldReturnTooManyRequests()
    {
        // Arrange
        using var fixture = new LimitedHost();
        var client = fixture.CreateClient();
        var statuses = new List<HttpStatusCode>();

        // Act
        for (var attempt = 0; attempt < 6; attempt++)
        {
            var response = await client.PostAsJsonAsync("/auth/password-reset/request", new { Email = $"limit{attempt}@example.test" });
            statuses.Add(response.StatusCode);
        }

        // Assert
        Assert.Multiple(
            () => Assert.All(statuses.Take(5), status => Assert.Equal(HttpStatusCode.OK, status)),
            () => Assert.Equal(HttpStatusCode.TooManyRequests, statuses[5]));
    }

    [Fact]
    public async Task ResetConfirm_WhenEleventhRequestInAMinute_ShouldReturnTooManyRequests()
    {
        // Arrange
        using var fixture = new LimitedHost();
        var client = fixture.CreateClient();
        var statuses = new List<HttpStatusCode>();

        // Act
        for (var attempt = 0; attempt < 11; attempt++)
        {
            var response = await client.PostAsJsonAsync(
                "/auth/password-reset/confirm",
                new { Email = "nobody@example.test", Token = "bogus", NewPassword = "Another-Horse-46!", ConfirmPassword = "Another-Horse-46!" });
            statuses.Add(response.StatusCode);
        }

        // Assert
        Assert.Multiple(
            () => Assert.All(statuses.Take(10), status => Assert.NotEqual(HttpStatusCode.TooManyRequests, status)),
            () => Assert.Equal(HttpStatusCode.TooManyRequests, statuses[10]));
    }

    [Fact]
    public void AddAuthRateLimiter_WhenTheHostHasAGlobalLimiter_ShouldRefuseToReplaceIt()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddRateLimiter(options => options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ => RateLimitPartition.GetNoLimiter("host")));
        services.AddAuthRateLimiter(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        // Act
        var error = Record.Exception(() => provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value);

        // Assert
        Assert.Contains(nameof(AuthRateLimits), Assert.IsType<InvalidOperationException>(error).Message);
    }

    private static RateLimitPartition<string>? PartitionOf(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Connection.RemoteIpAddress = IPAddress.Parse(_address);
        var limits = new AuthRateLimits(new ConfigurationBuilder().Build());
        return limits.TryGetRecoveryPartition(context, out var recovery) ? recovery
            : limits.TryGetSharedPartition(context, out var shared) ? shared
            : null;
    }

    /// <summary>The test application with its real budgets.</summary>
    private sealed class LimitedHost : WebApplicationFactory<Program>
    {
        private readonly string _name = $"limits-{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Sample:Database", _name);
            builder.UseSetting("Email:PublicBaseUrl", "https://localhost:5103");
            builder.UseSetting("Emailing:TemplatesPath", Path.Combine(Path.GetTempPath(), "dif-auth-" + _name, "email-templates.json"));
        }
    }
}
