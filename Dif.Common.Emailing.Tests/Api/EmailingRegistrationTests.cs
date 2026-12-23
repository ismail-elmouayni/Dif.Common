namespace Dif.Common.Emailing.Tests.Api;

using System.Threading.RateLimiting;
using Dif.Common.Emailing.Api;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>The start-up checks: a wrong host fails at start and says which setting to change.</summary>
public class EmailingRegistrationTests
{
    [Theory]
    [InlineData("Production", "true", true)]
    [InlineData("Staging", "true", true)]
    [InlineData("Development", "true", false)]
    [InlineData("devlocal", "true", false)]
    [InlineData("Production", "false", false)]
    public void ThrowIfEnabledOutsideLocal_WhenEnvironmentIsChecked_ShouldRefuseOnlyTheEnabledApiOutsideLocal(string environment, string enabled, bool refused)
    {
        // Arrange
        var builder = CreateBuilder(environment, enabled);

        // Act
        var error = Record.Exception(() => EmailingApiGuard.ThrowIfEnabledOutsideLocal(builder.Configuration, builder.Environment, ["DevLocal"]));

        // Assert
        Assert.Equal(refused ? "Emailing:TestApi:Enabled must not be set outside the Development or DevLocal environment." : null, error?.Message);
    }

    [Fact]
    public void AddEmailing_WhenTheApiIsEnabledOutsideLocal_ShouldRefuseToRegister()
    {
        // Arrange
        var builder = CreateBuilder("Production", "true");

        // Act
        var error = Record.Exception(() => AddEmailing(builder));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    [Fact]
    public void AddEmailing_WhenProductNameIsMissing_ShouldNameTheOption()
    {
        // Arrange
        var builder = CreateBuilder("Development", "false");

        // Act
        var error = Record.Exception(() => builder.Services.AddEmailing(builder.Configuration, builder.Environment, _ => { }));

        // Assert
        Assert.Contains("ProductName", error?.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void MapEmailingApi_WhenTheHostHasNoPolicy_ShouldRefuseToMap()
    {
        // Arrange
        var builder = CreateBuilder("Development", "true");
        AddEmailing(builder, options => options.ApiPolicy = null);
        builder.Services.AddScoped<IEmailingCaller>(_ => Mock.Of<IEmailingCaller>());

        // Act
        var error = Map(builder);

        // Assert
        Assert.Contains("ApiPolicy", error?.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void MapEmailingApi_WhenTheHostRegistersNoCaller_ShouldRefuseToMap()
    {
        // Arrange
        var builder = CreateBuilder("Development", "true");
        AddEmailing(builder);

        // Act
        var error = Map(builder);

        // Assert
        Assert.Contains("IEmailingCaller", error?.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/emailing/templates", true)]
    [InlineData("/EMAILING", true)]
    [InlineData("/emailings", false)]
    [InlineData("/auth/login", false)]
    public void TryGetPartition_WhenPathIsGiven_ShouldLimitOnlyTheOperatorApi(string path, bool limited)
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        // Act
        var found = new EmailingRateLimits(CreateBuilder("Development", "true").Configuration).TryGetPartition(context, out var partition);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(limited, found),
            () => Assert.Equal(limited ? "emailing:unknown" : null, partition.PartitionKey));
    }

    [Fact]
    public async Task AddEmailingRateLimiter_WhenTheHostHasAGlobalLimiter_ShouldRefuseToReplaceIt()
    {
        // Arrange
        var builder = CreateBuilder("Development", "true");
        builder.Services.AddRateLimiter(options => options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ => RateLimitPartition.GetNoLimiter("host")));
        builder.Services.AddEmailingRateLimiter(builder.Configuration);
        await using var provider = builder.Services.BuildServiceProvider();

        // Act
        var error = Record.Exception(() => provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value);

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    private static WebApplicationBuilder CreateBuilder(string environment, string enabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Emailing:TestApi:Enabled"] = enabled });
        return builder;
    }

    private static void AddEmailing(WebApplicationBuilder builder, Action<EmailingOptions>? change = null) =>
        builder.Services.AddEmailing(builder.Configuration, builder.Environment, options =>
        {
            options.ProductName = EmailTemplateIds.ProductName;
            options.ApiPolicy = "operator";
            change?.Invoke(options);
        });

    private static Exception? Map(WebApplicationBuilder builder)
    {
        var app = builder.Build();
        return Record.Exception(() => app.MapEmailingApi());
    }
}
