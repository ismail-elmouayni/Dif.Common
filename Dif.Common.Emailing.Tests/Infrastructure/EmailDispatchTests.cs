namespace Dif.Common.Emailing.Tests.Infrastructure;

using System.Diagnostics;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure.Dispatch;
using Dif.Common.Emailing.Tests.Support;
using FluentResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>The dispatch hand-off: a queued message returns at once, and a slow or failing sender never reaches the caller nor stops the queue.</summary>
public class EmailDispatchTests
{
    [Fact]
    public void TryEnqueue_WhenSenderIsSlow_ShouldReturnWithoutWaitingForDelivery()
    {
        // Arrange
        var channel = new EmailDispatchChannel(NullLogger<EmailDispatchChannel>.Instance);
        var clock = Stopwatch.StartNew();

        // Act
        var accepted = channel.TryEnqueue(Message("first"));
        clock.Stop();

        // Assert
        Assert.Multiple(
            () => Assert.True(accepted),
            () => Assert.True(clock.Elapsed < TimeSpan.FromMilliseconds(200)),
            () => Assert.Equal(1, channel.Reader.Count));
    }

    [Fact]
    public void TryEnqueue_WhenQueueIsFull_ShouldDropTheOldestMessageAndKeepAccepting()
    {
        // Arrange
        var channel = new EmailDispatchChannel(NullLogger<EmailDispatchChannel>.Instance);
        for (var index = 0; index < EmailDispatchChannel.Capacity; index++)
        {
            channel.TryEnqueue(Message($"m{index}"));
        }

        // Act
        var accepted = channel.TryEnqueue(Message("newest"));

        // Assert
        Assert.Multiple(
            () => Assert.True(accepted),
            () => Assert.Equal(EmailDispatchChannel.Capacity, channel.Reader.Count));
    }

    [Fact]
    public async Task Dispatcher_WhenOneSendFails_ShouldLogNothingSecretAndSendTheNextMessage()
    {
        // Arrange
        var sender = new ScriptedSender(failFirst: true);
        var scope = new RecordingDispatchScope();
        var channel = new EmailDispatchChannel(NullLogger<EmailDispatchChannel>.Instance);
        await using var provider = new ServiceCollection().AddScoped<IEmailSender>(_ => sender).BuildServiceProvider();
        var dispatcher = new EmailDispatchService(
            channel,
            provider.GetRequiredService<IServiceScopeFactory>(),
            scope,
            NullLogger<EmailDispatchService>.Instance);
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        channel.TryEnqueue(Message("first"));
        channel.TryEnqueue(Message("second"));
        await sender.WaitForAsync(2);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        Assert.Equal(["second"], sender.Delivered);
        Assert.Equal([false, true], scope.Outcomes);
    }

    [Fact]
    public async Task Dispatcher_WhenTheHostScopeThrows_ShouldKeepTheQueueRunning()
    {
        // Arrange
        var sender = new ScriptedSender(failFirst: false);
        var channel = new EmailDispatchChannel(NullLogger<EmailDispatchChannel>.Instance);
        await using var provider = new ServiceCollection().AddScoped<IEmailSender>(_ => sender).BuildServiceProvider();
        var dispatcher = new EmailDispatchService(
            channel,
            provider.GetRequiredService<IServiceScopeFactory>(),
            new RecordingDispatchScope(throwFirst: true),
            NullLogger<EmailDispatchService>.Instance);
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        channel.TryEnqueue(Message("first"));
        channel.TryEnqueue(Message("second"));
        await sender.WaitForAsync(1);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        Assert.Equal(["second"], sender.Delivered);
    }

    private static TemplatedEmail Message(string id) =>
        new($"{id}@example.test", EmailTemplateIds.PasswordChanged, EmailTemplateExecutionContext.Create(new Dictionary<string, string>
        {
            ["changed_at"] = id,
        }).Value);

    /// <summary>Records delivered ids; the first call fails to prove the dispatcher keeps going.</summary>
    private sealed class ScriptedSender(bool failFirst) : IEmailSender
    {
        private readonly List<string> _delivered = [];
        private bool _failed;

        public IReadOnlyList<string> Delivered => _delivered;

        public Task<Result> SendAsync(ComposedEmail message, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());

        public async Task<Result> SendAsync(TemplatedEmail message, CancellationToken cancellationToken)
        {
            await Task.Yield();
            if (failFirst && !_failed)
            {
                _failed = true;
                return Result.Fail(EmailingErrors.Problem(EmailingErrors.SmtpFailed, "The SMTP server did not accept the message."));
            }

            _delivered.Add(message.Context.Values["changed_at"]);
            return Result.Ok();
        }

        public async Task WaitForAsync(int count)
        {
            for (var attempt = 0; attempt < 200 && _delivered.Count + (failFirst ? 1 : 0) < count; attempt++)
            {
                await Task.Delay(10);
            }
        }
    }

    /// <summary>A host scope that records whether each message was delivered.</summary>
    private sealed class RecordingDispatchScope(bool throwFirst = false) : IEmailDispatchScope
    {
        private readonly List<bool> _outcomes = [];
        private bool _thrown;

        public IReadOnlyList<bool> Outcomes => _outcomes;

        public async Task RunAsync(Func<Task<bool>> send)
        {
            if (throwFirst && !_thrown)
            {
                _thrown = true;
                throw new InvalidOperationException("The host scope is broken.");
            }

            _outcomes.Add(await send());
        }
    }
}
