namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>The severity of a message. The view chooses the ARIA role from it (errors and warnings are alerts, the rest are status).</summary>
public enum AiNoticeSeverity
{
    Info,
    Warning,
    Error,
}

/// <summary>
/// A message shown by a panel. The view renders it and builds the links the flags ask for (the host knows the URLs; the ViewModel never does).
/// </summary>
/// <param name="Text">The text, already in the current culture.</param>
/// <param name="Severity">The severity of the message.</param>
/// <param name="LinksToPolicy">True when the message offers a link to the tenant AI policy (shown to administrators only).</param>
/// <param name="LinksToConnections">True when the message offers a link to the connections page.</param>
public sealed record AiNotice(string Text, AiNoticeSeverity Severity, bool LinksToPolicy = false, bool LinksToConnections = false);
