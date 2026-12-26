namespace Dif.Common.AiHarness.Contracts;

/// <summary>A web page an answer relies on. The title comes from the page: it is untrusted text. The address is http or https.</summary>
public sealed record AiWebSource(string Title, string Url)
{
    /// <summary>True for an absolute http or https address, the only kind that is ever shown as a link.</summary>
    public static bool IsWebAddress(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
