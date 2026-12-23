namespace Dif.Common.Emailing.Application;

/// <summary>The operator of the current request: the subject written to the audit lines and the address a test email may always be sent to.</summary>
public interface IEmailingCaller
{
    string? Subject { get; }

    string? Email { get; }
}

/// <summary>The default when the host registers no caller. The operator API refuses to be mapped with it.</summary>
internal sealed class UnavailableEmailingCaller : IEmailingCaller
{
    public string? Subject => null;

    public string? Email => null;
}
