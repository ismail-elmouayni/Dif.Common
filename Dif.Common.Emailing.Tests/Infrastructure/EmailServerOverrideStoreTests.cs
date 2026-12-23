namespace Dif.Common.Emailing.Tests.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

/// <summary>The stored override in the context of a host, and the table it maps. PostgreSQL behavior is tested by the host.</summary>
public class EmailServerOverrideStoreTests
{
    [Fact]
    public async Task SaveAsync_WhenAnOverrideIsSavedThenDeleted_ShouldReadItBackThenReturnNothing()
    {
        // Arrange
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var sut = scope.ServiceProvider.GetRequiredService<IEmailServerOverrideStore>();
        var settings = EmailServerSettings.Create("mail.example.test", 587, SmtpSecurity.StartTls, "mailer", "no-reply@example.test", "https://app.example.test", isDevelopment: false).Value;

        // Act
        var saved = await sut.SaveAsync(new EmailServerOverrideRecord(settings, "envelope", DateTimeOffset.UnixEpoch, "admin-1"), CancellationToken.None);
        var read = await sut.GetAsync(CancellationToken.None);
        var deleted = await sut.DeleteAsync(CancellationToken.None);
        var afterDelete = await sut.GetAsync(CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(saved.IsSuccess && deleted.IsSuccess),
            () => Assert.Equal("mail.example.test", read.Value?.Settings.Host),
            () => Assert.Equal("envelope", read.Value?.ProtectedPassword),
            () => Assert.Equal("admin-1", read.Value?.UpdatedBySubject),
            () => Assert.Null(afterDelete.Value));
    }

    [Fact]
    public void ApplyEmailing_WhenMappedForPostgres_ShouldKeepTheTableItsSingleRowRuleAndItsConcurrencyToken()
    {
        // Arrange: the model is built without opening a connection.
        using var context = new SampleContext(new DbContextOptionsBuilder<SampleContext>().UseNpgsql("Host=unused").Options);

        // Act
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(EmailServerOverride))!;

        // Assert
        Assert.Multiple(
            () => Assert.Equal("EmailServerOverrides", entity.GetTableName()),
            () => Assert.Equal("\"Id\" = 1", entity.GetCheckConstraints().Single(rule => rule.Name == "CK_EmailServerOverrides_SingleRow").Sql),
            () => Assert.True(entity.FindProperty("xmin")!.IsConcurrencyToken),
            () => Assert.Equal("xid", entity.FindProperty("xmin")!.GetColumnType()),
            () => Assert.Equal(4096, entity.FindProperty("ProtectedPassword")!.GetMaxLength()));
    }

    private static ServiceProvider CreateProvider()
    {
        var builder = new Microsoft.Extensions.Hosting.HostApplicationBuilder(new Microsoft.Extensions.Hosting.HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Services.AddDbContext<SampleContext>(options => options.UseInMemoryDatabase($"store-{Guid.NewGuid():N}"));
        builder.Services
            .AddEmailing(builder.Configuration, builder.Environment, options => options.ProductName = "Sample App")
            .AddEntityFrameworkStore<SampleContext>();
        return builder.Services.BuildServiceProvider();
    }
}
