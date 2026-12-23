namespace Dif.Common.Emailing.Application;

/// <summary>Whether the host runs in a local environment. Relaxes only the HTTPS rule for links and the loopback hosts of the test API.</summary>
public interface IEmailingEnvironment
{
    bool IsDevelopment { get; }
}
