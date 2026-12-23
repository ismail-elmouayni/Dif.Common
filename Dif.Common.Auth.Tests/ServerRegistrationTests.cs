namespace Dif.Common.Auth.Tests;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Domain;
using Dif.Common.Auth.TestHost;
using Dif.Common.Auth.Tests.Flows;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;

/// <summary>What the registration refuses at start, and what it stores.</summary>
[Collection(AuthenticationCollection.Name)]
public class ServerRegistrationTests(AuthenticationFixture fixture)
{
    [Fact]
    public void AddAuthServer_WhenNoKeyIsChosen_ShouldRefuseAndNameBothChoices()
    {
        // Act
        var error = Record.Exception(() => Register(options => options.ProductName = "Sample App"));

        // Assert
        var message = Assert.IsType<InvalidOperationException>(error).Message;
        Assert.Multiple(
            () => Assert.Contains(nameof(AuthServerKeys.Use), message),
            () => Assert.Contains(nameof(AuthServerKeys.UseTemporary), message));
    }

    [Fact]
    public void AddAuthServer_WhenProductNameIsMissing_ShouldRefuse()
    {
        var error = Record.Exception(() => Register(options => options.Keys.UseTemporary()));

        Assert.Contains(nameof(AuthServerOptions.ProductName), Assert.IsType<InvalidOperationException>(error).Message);
    }

    [Fact]
    public void AddAuthServer_WhenCertificatesAreGiven_ShouldSignAndEncryptWithThem()
    {
        // Arrange
        using var signing = Certificate("CN=signing", X509KeyUsageFlags.DigitalSignature);
        using var encryption = Certificate("CN=encryption", X509KeyUsageFlags.KeyEncipherment);

        // Act
        using var provider = Register(options =>
        {
            options.ProductName = "Sample App";
            options.Keys.Use(signing, encryption);
        }).BuildServiceProvider();
        var server = provider.GetRequiredService<IOptions<OpenIddictServerOptions>>().Value;

        // Assert
        Assert.Multiple(
            () => Assert.Contains(signing.Thumbprint, server.SigningCredentials.Select(item => item.Kid)),
            () => Assert.Contains(encryption.Thumbprint, server.EncryptionCredentials.Select(item => item.Key.KeyId)));
    }

    [Fact]
    public async Task Start_WhenNoStoreIsRegistered_ShouldNameTheMissingCall()
    {
        // Arrange
        await using var provider = Register(options =>
        {
            options.ProductName = "Sample App";
            options.Keys.UseTemporary();
        }).BuildServiceProvider();
        var seeding = provider.GetServices<IHostedService>().Single(service => service.GetType().Name == "AuthSeedingService");

        // Act
        var error = await Record.ExceptionAsync(() => seeding.StartAsync(CancellationToken.None));

        // Assert
        Assert.Contains("AddEntityFrameworkStores", Assert.IsType<InvalidOperationException>(error).Message);
    }

    [Theory]
    [InlineData("TokenLifetimeMinutes", "4", "Authentication:PasswordReset:TokenLifetimeMinutes must be between 5 and 1440.")]
    [InlineData("TokenLifetimeMinutes", "1441", "Authentication:PasswordReset:TokenLifetimeMinutes must be between 5 and 1440.")]
    [InlineData("RequestsPerAddressPerHour", "0", "Authentication:PasswordReset:RequestsPerAddressPerHour must be at least 1.")]
    public void PasswordReset_WhenOutOfBounds_ShouldBeRefused(string key, string value, string expected)
    {
        // Arrange
        using var provider = Register(
            options =>
            {
                options.ProductName = "Sample App";
                options.Keys.UseTemporary();
            },
            new Dictionary<string, string?> { [$"Authentication:PasswordReset:{key}"] = value }).BuildServiceProvider();

        // Act
        var error = Record.Exception(() => provider.GetRequiredService<PasswordResetOptions>());

        // Assert
        Assert.Contains(expected, Assert.IsType<OptionsValidationException>(error).Message);
    }

    [Fact]
    public async Task Start_WhenRun_ShouldSeedTheRolesAndThePublicWebClient()
    {
        // Arrange
        using var scope = fixture.Services.CreateScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var client = await applications.FindByClientIdAsync(SampleClients.Web);
        var descriptor = new OpenIddictApplicationDescriptor();

        // Act
        await applications.PopulateAsync(descriptor, client!);
        var hasRole = await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>().RoleExistsAsync("operator");

        // Assert
        Assert.Multiple(
            () => Assert.True(hasRole),
            () => Assert.Equal("public", descriptor.ClientType),
            () => Assert.Null(descriptor.ConsentType),
            () => Assert.Null(descriptor.DisplayName),
            () => Assert.Equal(new Uri(AuthenticationFixture.RedirectUri), Assert.Single(descriptor.RedirectUris)),
            () => Assert.Equal(new Uri("https://localhost:5002/signout-callback-oidc"), Assert.Single(descriptor.PostLogoutRedirectUris)),
            () => Assert.Equal("ft:pkce", Assert.Single(descriptor.Requirements)),
            () => Assert.Equal(
                ["ept:authorization", "ept:end_session", "ept:token", "gt:authorization_code", "gt:refresh_token", "rst:code", "scp:email", "scp:offline_access", "scp:openid", "scp:profile", "scp:roles"],
                descriptor.Permissions.Order(StringComparer.Ordinal)));
    }

    /// <summary>Existing databases must stay readable, so no table or column takes its name from a .NET type.</summary>
    [Fact]
    public void Model_WhenRead_ShouldKeepTheTableAndColumnNames()
    {
        // Arrange
        using var scope = fixture.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<SampleContext>().Model;

        // Act
        var tables = model.GetEntityTypes().Select(entity => entity.GetTableName()!).Order(StringComparer.Ordinal);
        var accountColumns = model.FindEntityType(typeof(AuthUser))!.GetProperties().Select(property => property.GetColumnName()).Order(StringComparer.Ordinal);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(
                [
                    "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens", "AspNetUsers",
                    "OpenIddictApplications", "OpenIddictAuthorizations", "OpenIddictScopes", "OpenIddictTokens",
                ],
                tables),
            () => Assert.Equal(
                [
                    "AccessFailedCount", "ConcurrencyStamp", "DisplayName", "Email", "EmailConfirmed", "Id", "IsDisabled", "LockoutEnabled", "LockoutEnd",
                    "NormalizedEmail", "NormalizedUserName", "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "SecurityStamp", "TwoFactorEnabled", "UserName",
                ],
                accountColumns));
    }

    private static ServiceCollection Register(Action<AuthServerOptions> configure, IDictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthServer(new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build(), configure);
        return services;
    }

    private static X509Certificate2 Certificate(string name, X509KeyUsageFlags usage)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(name, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(usage, critical: true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}
