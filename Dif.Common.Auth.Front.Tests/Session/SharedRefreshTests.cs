namespace Dif.Common.Auth.Front.Tests.Session;

using Dif.Common.Auth.Client.Session;
using Microsoft.Extensions.Time.Testing;

/// <summary>How long the result of a refresh is shared.</summary>
public sealed class SharedRefreshTests
{
    private readonly FakeTimeProvider _clock = new();
    private int _calls;

    [Theory]
    [InlineData(OAuthTokenOutcome.Refreshed, 1799, 1)]
    [InlineData(OAuthTokenOutcome.Refreshed, 1800, 2)]
    [InlineData(OAuthTokenOutcome.Refused, 29, 1)]
    [InlineData(OAuthTokenOutcome.Refused, 30, 2)]
    [InlineData(OAuthTokenOutcome.Unavailable, 0, 2)]
    public async Task RefreshAsync_WhenPresentedAgain_ShouldRepeatTheCallOnlyAfterTheRetention(OAuthTokenOutcome outcome, int elapsedSeconds, int expectedCalls)
    {
        // Arrange
        var shared = new SharedRefresh(_clock);
        await shared.RefreshAsync("rt-1", _ => Answer(outcome));

        // Act
        _clock.Advance(TimeSpan.FromSeconds(elapsedSeconds));
        for (var attempt = 0; attempt < 100 && (attempt == 0 || _calls < expectedCalls); attempt++)
        {
            await Task.Delay(20); // the entry is removed on the thread pool
            await shared.RefreshAsync("rt-1", _ => Answer(outcome));
        }

        // Assert
        Assert.Equal(expectedCalls, _calls);
    }

    [Fact]
    public async Task RefreshAsync_WhenTheCallThrows_ShouldThrowAndTryAgain()
    {
        // Arrange
        var shared = new SharedRefresh(_clock);

        // Act
        var error = await Record.ExceptionAsync(() => shared.RefreshAsync("rt-1", _ => throw new FormatException()));
        var second = await shared.RefreshAsync("rt-1", _ => Answer(OAuthTokenOutcome.Refreshed));

        // Assert
        Assert.Multiple(
            () => Assert.IsType<FormatException>(error),
            () => Assert.Equal(OAuthTokenOutcome.Refreshed, second.Outcome));
    }

    [Fact]
    public async Task RefreshAsync_WhenTokensDiffer_ShouldNotShare()
    {
        // Arrange
        var shared = new SharedRefresh(_clock);

        // Act
        await shared.RefreshAsync("rt-1", _ => Answer(OAuthTokenOutcome.Refreshed));
        await shared.RefreshAsync("rt-2", _ => Answer(OAuthTokenOutcome.Refreshed));

        // Assert
        Assert.Equal(2, _calls);
    }

    private Task<OAuthTokenResult> Answer(OAuthTokenOutcome outcome)
    {
        _calls++;
        return Task.FromResult(new OAuthTokenResult(outcome));
    }
}
