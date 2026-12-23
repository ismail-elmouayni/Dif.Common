namespace Dif.Common.Emailing.Application;

/// <summary>
/// <c>Emailing:TestApi</c>. Disabled by default: the routes are not mapped unless <see cref="Enabled"/> is set (local environments only).
/// Approved hosts and recipient domains extend the built-in rules and are empty by default.
/// </summary>
public sealed class EmailingTestApiOptions
{
    public bool Enabled { get; set; }

    public string[] AllowedHosts { get; set; } = [];

    public string[] AllowedRecipientDomains { get; set; } = [];

    public bool AllowPrivateHosts { get; set; }
}
