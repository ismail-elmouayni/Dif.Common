namespace Dif.Common.Auth.Tests.Support;

using Dif.Common.Emailing.Application.Messaging;

/// <summary>Test double for the in-process dispatch queue: keeps every accepted message for inspection.</summary>
public sealed class CapturingEmailDispatcher : IEmailDispatcher
{
    public List<TemplatedEmail> Accepted { get; } = [];

    public Func<TemplatedEmail, bool> Accept { get; set; } = _ => true;

    public bool TryEnqueue(TemplatedEmail message)
    {
        if (!Accept(message))
        {
            return false;
        }

        Accepted.Add(message);
        return true;
    }
}
