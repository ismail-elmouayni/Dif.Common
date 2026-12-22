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
/// texts come from the package resources in the configured culture, and the branding name and the stylesheet come from <see cref="AiMcpOptions"/>.
/// Every client-supplied value is HTML-encoded, and the response carries framing, caching and referrer protections.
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
        html.Append("<section class=\"notice\" aria-labelledby=\"transfer-title\"><h2 id=\"transfer-title\">").Append(Encode(Text("Consent.TransferTitle", culture)))
            .Append("</h2><p>").Append(Encode(Text("Consent.TransferText", culture))).Append("</p></section>");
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
        return EndPage(html);
    }

    /// <summary>A page that only states the problem, for a refused or failed consent.</summary>
    public static string Error(string message, AiMcpOptions options, CultureInfo culture)
    {
        var html = StartPage(Text("Consent.ErrorTitle", culture), options, culture);
        html.Append("<h1>").Append(Encode(Text("Consent.ErrorTitle", culture))).Append("</h1><p class=\"error\" role=\"alert\">")
            .Append(Encode(message)).Append("</p>");
        return EndPage(html);
    }

    /// <summary>Protects every consent HTML response against framing, caching and referrer leakage.</summary>
    public static IResult Html(HttpContext http, string body, int statusCode = StatusCodes.Status200OK, string? styleHash = null)
    {
        var headers = http.Response.Headers;
        headers["X-Frame-Options"] = "DENY";
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; style-src 'unsafe-inline'; form-action 'self'";
        headers["Cache-Control"] = "no-store";
        headers["Referrer-Policy"] = "no-referrer";
        return Results.Content(body, "text/html; charset=utf-8", statusCode: statusCode);
    }

    /// <summary>The SHA-256 hash of an inline style, for a host that prefers a hashed style-src to the inline stylesheet.</summary>
    public static string StyleHash(string style) =>
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(style.Replace("\r\n", "\n", StringComparison.Ordinal))));

    private static StringBuilder StartPage(string title, AiMcpOptions options, CultureInfo culture)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"").Append(Encode(culture.TwoLetterISOLanguageName)).Append("\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>").Append(Encode(title)).Append(" — ")
            .Append(Encode(BrandOf(options))).Append("</title>");
        if (!string.IsNullOrWhiteSpace(options.ConsentCssUrl))
        {
            html.Append("<link rel=\"stylesheet\" href=\"").Append(Encode(options.ConsentCssUrl)).Append("\">");
        }

        html.Append("</head><body><main><div class=\"top\"><div class=\"brand\">").Append(Encode(BrandOf(options))).Append("</div></div>");
        return html;
    }

    private static string EndPage(StringBuilder html) => html.Append("</main></body></html>").ToString();

    private static string BrandOf(AiMcpOptions options) =>
        string.IsNullOrWhiteSpace(options.ConsentBrandName) ? "AI" : options.ConsentBrandName;

    private static string Text(string key, CultureInfo culture) => AiServerTexts.Get(key, culture);

    private static string Format(string key, CultureInfo culture, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get(key, culture), arguments);

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
