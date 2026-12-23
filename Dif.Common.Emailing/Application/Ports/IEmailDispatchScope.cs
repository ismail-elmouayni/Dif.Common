namespace Dif.Common.Emailing.Application;

/// <summary>
/// Wraps the sending of one queued message, for example in a trace of the host. An implementation awaits <c>send</c> exactly once; the
/// result is false when the message was not delivered (the failure is already logged). Registered as a singleton.
/// </summary>
public interface IEmailDispatchScope
{
    Task RunAsync(Func<Task<bool>> send);
}

/// <summary>The default: only runs the delegate.</summary>
internal sealed class PassThroughEmailDispatchScope : IEmailDispatchScope
{
    public Task RunAsync(Func<Task<bool>> send) => send();
}
