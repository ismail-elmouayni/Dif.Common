namespace Dif.Common.Emailing.Application.Messaging;

/// <summary>
/// In-process hand-off of mail. A request returns after <see cref="TryEnqueue"/>, so its duration never tells whether a message was
/// delivered. The queue is bounded and not persisted; the dispatcher sends and logs failures.
/// </summary>
public interface IEmailDispatcher
{
    /// <summary>False when the message was refused (queue closed or full with nothing to drop).</summary>
    bool TryEnqueue(TemplatedEmail message);
}
