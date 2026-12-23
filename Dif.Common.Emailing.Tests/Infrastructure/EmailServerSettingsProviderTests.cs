namespace Dif.Common.Emailing.Tests.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure;
using FluentResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>
/// A load that started before <c>Invalidate</c> must not repopulate the cache with its older view.
/// </summary>
public class EmailServerSettingsProviderTests
{
    [Fact]
    public async Task GetAsync_WhenInvalidatedWhileALoadIsInFlight_ShouldNotCacheTheStaleView()
    {
        // Arrange
        var store = new GatedOverrideStore();
        var sut = CreateProvider(store);

        // Act
        var stale = sut.GetAsync(CancellationToken.None);
        await store.Entered.Task;
        sut.Invalidate();
        store.Release();
        await stale;
        var fresh = await sut.GetAsync(CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(2, store.Reads),
            () => Assert.Equal("fresh.example.test", fresh.Value.Settings.Host),
            () => Assert.Equal(EmailServerSource.Override, fresh.Value.Source));
    }

    [Fact]
    public async Task GetAsync_WhenNothingChanged_ShouldServeTheCachedViewWithoutReadingTheStoreAgain()
    {
        // Arrange
        var store = new GatedOverrideStore();
        store.Release();
        var sut = CreateProvider(store);

        // Act
        await sut.GetAsync(CancellationToken.None);
        await sut.GetAsync(CancellationToken.None);

        // Assert
        Assert.Equal(1, store.Reads);
    }

    private static EmailServerSettingsProvider CreateProvider(IEmailServerOverrideStore store)
    {
        var services = new ServiceCollection();
        services.AddSingleton(store);
        var options = Options.Create(new SmtpEmailOptions
        {
            Host = "smtp.example.test",
            FromAddress = "no-reply@example.test",
            PublicBaseUrl = "https://app.example.test",
        });
        return new EmailServerSettingsProvider(options, new ProductionEnvironment(), services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
    }

    private sealed class ProductionEnvironment : IEmailingEnvironment
    {
        public bool IsDevelopment => false;
    }

    /// <summary>The first read waits on a gate so the test can invalidate while it is in flight; later reads return the new row.</summary>
    private sealed class GatedOverrideStore : IEmailServerOverrideStore
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Reads { get; private set; }

        public void Release() => _gate.TrySetResult();

        public async Task<Result<EmailServerOverrideRecord?>> GetAsync(CancellationToken cancellationToken)
        {
            Reads++;
            if (Reads == 1)
            {
                Entered.TrySetResult();
                await _gate.Task;
                return Result.Ok<EmailServerOverrideRecord?>(null);
            }

            var settings = EmailServerSettings.Create("fresh.example.test", 587, SmtpSecurity.StartTls, null, "no-reply@example.test", "https://app.example.test", isDevelopment: false).Value;
            return Result.Ok<EmailServerOverrideRecord?>(new EmailServerOverrideRecord(settings, null, DateTimeOffset.UnixEpoch, "operator-1"));
        }

        public Task<Result> SaveAsync(EmailServerOverrideRecord record, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());

        public Task<Result> DeleteAsync(CancellationToken cancellationToken) => Task.FromResult(Result.Ok());
    }
}
