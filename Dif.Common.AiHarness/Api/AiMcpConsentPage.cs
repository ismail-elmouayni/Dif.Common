using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Domain.Mcp;
using Microsoft.AspNetCore.Http;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// The server-rendered consent and error pages of the external MCP server. It is served by the host's authorization endpoint (not a Blazor page). All
/// texts come from the package resources in the configured culture; the brand name and the inline theme and behavior come from <see cref="AiMcpOptions"/>.
/// Every client-supplied value is HTML-encoded. The Content-Security-Policy allows no other script or style than the inline elements of the page, each by
/// its SHA-256 hash, and the response carries framing, caching and referrer protections.
/// </summary>
public static class AiMcpConsentPage
{
    /// <summary>
    /// Renders the consent: the declared client name (not verified), the tenant choice among the tenants the host declares, the granted rights and the
    /// transfer notice. <paramref name="parameters"/> are the host's authorization request values, echoed as hidden fields.
    /// </summary>
    public static string Render(
        McpConsentView view,
        string antiforgeryToken,
        IReadOnlyDictionary<string, string> parameters,
        string? error,
        AiMcpOptions options,
        string authorizePath,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(view);
        var brand = BrandOf(options);
        var html = StartPage(Text("Consent.Title", culture), options, culture);
        html.Append("<h1>").Append(Encode(Format("Consent.Heading", culture, brand))).Append("</h1>");
        html.Append("<p class=\"intro\">").Append(Encode(Text("Consent.Intro", culture))).Append("</p>");
        if (error is not null)
        {
            html.Append("<p class=\"error\" role=\"alert\">").Append(Encode(error)).Append("</p>");
        }

        html.Append("<div class=\"client\"><div><strong>").Append(Encode(view.ClientName)).Append("</strong><span class=\"help\">")
            .Append(Encode(Format("Consent.ClientNotice", culture, brand))).Append("</span></div></div>");
        AppendTransferNotice(html, culture);
        html.Append("<form method=\"post\" action=\"").Append(Encode(authorizePath)).Append("\">");
        html.Append("<input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"").Append(Encode(antiforgeryToken)).Append("\">");
        foreach (var (name, value) in parameters)
        {
            html.Append("<input type=\"hidden\" name=\"").Append(Encode(name)).Append("\" value=\"").Append(Encode(value)).Append("\">");
        }

        html.Append("<fieldset><legend>").Append(Encode(Text("Consent.TenantLegend", culture))).Append("</legend>");
        if (view.Tenants.Count == 0)
        {
            html.Append("<p>").Append(Encode(Text("Consent.NoTenant", culture))).Append("</p>");
        }
        else
        {
            html.Append("<label for=\"tenantId\">").Append(Encode(Text("Consent.TenantLabel", culture)))
                .Append("</label><select id=\"tenantId\" name=\"tenantId\" required>");
            foreach (var tenant in view.Tenants)
            {
                html.Append("<option value=\"").Append(tenant.TenantId.ToString("D")).Append("\">")
                    .Append(Encode(tenant.Name)).Append(" (").Append(Encode(tenant.Role)).Append(")</option>");
            }

            html.Append("</select>");
        }

        html.Append("</fieldset><fieldset><legend>").Append(Encode(Text("Consent.RightsLegend", culture))).Append("</legend>");
        html.Append("<div class=\"permission\"><strong>").Append(Encode(Text("Consent.ReadTitle", culture))).Append("</strong><p class=\"help\">")
            .Append(Encode(Text("Consent.ReadText", culture))).Append(" (<code>").Append(AiMcpScopes.Read).Append("</code>)</p></div>");
        if (view.Scopes.Contains(AiMcpScopes.Write, StringComparer.Ordinal))
        {
            html.Append("<div class=\"permission\"><input id=\"writeScope\" type=\"checkbox\" name=\"writeScope\" value=\"true\" checked>")
                .Append("<label for=\"writeScope\"><strong>").Append(Encode(Text("Consent.WriteTitle", culture))).Append("</strong>")
                .Append("<span class=\"help\">").Append(Encode(Text("Consent.WriteText", culture))).Append(" (<code>").Append(AiMcpScopes.Write)
                .Append("</code>)</span></label></div>");
        }

        html.Append("<p class=\"footnote\">").Append(Encode(Text("Consent.NoAdmin", culture))).Append("</p></fieldset>");
        html.Append("<div class=\"actions\"><button class=\"allow\" type=\"submit\" name=\"mcpDecision\" value=\"allow\"");
        if (view.Tenants.Count == 0)
        {
            html.Append(" disabled");
        }

        html.Append(">").Append(Encode(Text("Consent.Allow", culture))).Append("</button><button class=\"deny\" type=\"submit\" name=\"mcpDecision\" value=\"deny\" formnovalidate>")
            .Append(Encode(Text("Consent.Deny", culture))).Append("</button></div></form>");
        return EndPage(html, options);
    }

    /// <summary>A page that only states the problem, for a refused or failed consent.</summary>
    public static string Error(string message, AiMcpOptions options, CultureInfo culture)
    {
        var html = StartPage(Text("Consent.ErrorTitle", culture), options, culture);
        html.Append("<h1>").Append(Encode(Text("Consent.ErrorTitle", culture))).Append("</h1><p class=\"error\" role=\"alert\">")
            .Append(Encode(message)).Append("</p>");
        return EndPage(html, options);
    }

    /// <summary>
    /// Protects a consent HTML response against framing, caching and referrer leakage, and sets the Content-Security-Policy of the page: the inline
    /// style and scripts of <paramref name="options"/> are allowed by hash, nothing else.
    /// </summary>
    public static IResult Html(HttpContext http, string body, AiMcpOptions options, int statusCode = StatusCodes.Status200OK)
    {
        var headers = http.Response.Headers;
        headers["X-Frame-Options"] = "DENY";
        headers["Content-Security-Policy"] = ContentSecurityPolicy(options);
        headers["Cache-Control"] = "no-store";
        headers["Referrer-Policy"] = "no-referrer";
        return Results.Content(body, "text/html; charset=utf-8", statusCode: statusCode);
    }

    /// <summary>The Content-Security-Policy of the consent pages: the hashes of the inline assets, and no form action or other source.</summary>
    public static string ContentSecurityPolicy(AiMcpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var assets = options.Consent;
        var styles = SourcesOf(assets.Style);
        var scripts = SourcesOf(assets.HeadScript, assets.BodyScript);
        return $"default-src 'none'; frame-ancestors 'none'; style-src {styles}; script-src {scripts}; img-src data:; font-src data:";
    }

    private static void AppendTransferNotice(StringBuilder html, CultureInfo culture)
    {
        var title = Encode(Text("Consent.TransferTitle", culture));
        var text = Encode(Text("Consent.TransferText", culture));
        html.Append("<section class=\"notice\" aria-labelledby=\"transfer-title\"><h2 id=\"transfer-title\">").Append(title).Append("</h2>")
            .Append("<p id=\"transfer-fallback\" class=\"help\">").Append(text).Append("</p>")
            .Append("<button id=\"transfer-open\" type=\"button\" class=\"icon-button\" aria-label=\"").Append(Encode(Text("Consent.TransferOpen", culture)))
            .Append("\" aria-haspopup=\"dialog\" hidden>i</button></section>");
        html.Append("<dialog id=\"transfer-info\" aria-labelledby=\"transfer-dialog-title\"><div class=\"dialog-top\">")
            .Append("<h2 id=\"transfer-dialog-title\">").Append(title).Append("</h2>")
            .Append("<button id=\"transfer-close\" type=\"button\" class=\"icon-button\" aria-label=\"").Append(Encode(Text("Consent.Close", culture)))
            .Append("\">&times;</button></div><p>").Append(text).Append("</p></dialog>");
    }

    private static StringBuilder StartPage(string title, AiMcpOptions options, CultureInfo culture)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"").Append(Encode(culture.TwoLetterISOLanguageName)).Append("\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>").Append(Encode(title)).Append(" — ")
            .Append(Encode(BrandOf(options))).Append("</title>");
        AppendInline(html, "script", options.Consent.HeadScript);
        AppendInline(html, "style", options.Consent.Style);
        html.Append("</head><body><main><div class=\"top\"><div class=\"brand\">").Append(Encode(BrandOf(options))).Append("</div></div>");
        return html;
    }

    private static string EndPage(StringBuilder html, AiMcpOptions options)
    {
        html.Append("</main>");
        AppendInline(html, "script", options.Consent.BodyScript);
        return html.Append("</body></html>").ToString();
    }

    /// <summary>Emits one inline element when it has content. The content is written with LF line endings, the form the browser hashes.</summary>
    private static void AppendInline(StringBuilder html, string element, string content)
    {
        var normalized = Normalize(content);
        if (normalized.Length > 0)
        {
            html.Append('<').Append(element).Append('>').Append(normalized).Append("</").Append(element).Append('>');
        }
    }

    /// <summary>The source list of inline contents: one hash each, or 'none' when there is nothing inline.</summary>
    private static string SourcesOf(params string[] contents)
    {
        var hashes = contents
            .Select(Normalize)
            .Where(content => content.Length > 0)
            .Select(content => $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(content)))}'")
            .ToList();
        return hashes.Count == 0 ? "'none'" : string.Join(' ', hashes);
    }

    private static string Normalize(string content) => content.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string BrandOf(AiMcpOptions options) =>
        string.IsNullOrWhiteSpace(options.ConsentBrandName) ? "AI" : options.ConsentBrandName;

    private static string Text(string key, CultureInfo culture) => AiServerTexts.Get(key, culture);

    private static string Format(string key, CultureInfo culture, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get(key, culture), arguments);

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
