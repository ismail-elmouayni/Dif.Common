namespace Dif.Common.Auth.Api;

using System.Net;
using System.Text;
using System.Text.Json;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Contracts.Texts;

/// <summary>
/// The HTML of the sign-in page. The form, the field names and the hidden inputs are the contract of <see cref="ConnectEndpoints"/>; the
/// product supplies its name, logo and style values (<see cref="AuthPageOptions"/>). The page loads nothing: styles, icons and scripts are inline.
/// </summary>
public sealed class SignInPage(AuthServerOptions options, AuthEmailOptions emails, IAuthTexts texts)
{
    private const string _styles = """
        *{box-sizing:border-box}
        body{margin:0;min-height:100vh;display:grid;place-items:center;padding:var(--space-4);
        background:var(--background-workspace),var(--color-bg);
        color:var(--color-text);font-family:var(--font-sans);font-size:16px;line-height:1.5}
        main{width:min(26rem,100%);background:var(--color-surface);border:1px solid var(--color-border);border-radius:var(--radius-xl);
        box-shadow:var(--shadow-lg);padding:var(--space-6)}
        .top{display:flex;align-items:center;justify-content:space-between;gap:var(--space-3);margin-bottom:var(--space-5)}
        .brand{width:10rem;min-width:0}
        .brand svg{display:block;width:100%;height:auto}
        a.brand{display:block;border-radius:var(--radius-sm,4px)}
        a.brand:focus-visible{outline:2px solid var(--color-focus);outline-offset:2px}
        .brand .wm{fill:var(--color-text)}
        .theme-toggle{display:inline-grid;place-items:center;width:var(--target-min);height:var(--target-min);padding:0;
        border:1px solid var(--color-border);border-radius:var(--radius-pill);
        background:var(--color-surface);color:var(--color-text);font:inherit;cursor:pointer;
        transition:background-color var(--motion-fast),color var(--motion-fast)}
        .theme-toggle:hover{background:var(--color-hover)}
        .theme-toggle svg{width:var(--text-lg);height:var(--text-lg);fill:none;stroke:currentColor;stroke-width:1.5;stroke-linecap:round;stroke-linejoin:round}
        .theme-sun{display:none}
        [data-theme="dark"] .theme-sun{display:block}
        [data-theme="dark"] .theme-moon{display:none}
        h1{font-size:var(--text-xl);line-height:1.2;font-weight:600;margin:0 0 var(--space-1);color:var(--color-text)}
        p.sub{margin:0 0 var(--space-5);color:var(--color-text-muted)}
        label{display:block;font-size:var(--text-sm);font-weight:500;margin:0 0 var(--space-2)}
        input[type=email],input[type=password],input[type=text]{display:block;width:100%;height:2.75rem;padding:0 var(--space-3);margin:0 0 var(--space-4);
        border:1px solid var(--color-border-strong);border-radius:var(--radius-sm);background:var(--color-surface);color:var(--color-text);
        font:inherit;font-size:16px}
        input::placeholder{color:var(--color-placeholder)}
        .password-field{margin-bottom:var(--space-4)}
        input:focus-visible{outline:2px solid var(--color-focus);outline-offset:2px;border-color:var(--color-focus)}
        form button{display:block;width:100%;height:2.75rem;border:0;border-radius:var(--radius-pill);background:var(--color-primary);
        color:var(--color-on-primary);font:inherit;font-weight:600;cursor:pointer;transition:background-color var(--motion-fast)}
        form button:hover{background:var(--color-primary-strong)}
        form button:focus-visible,.theme-toggle:focus-visible{outline:2px solid var(--color-focus);outline-offset:2px}
        .forgot{margin:var(--space-4) 0 0;text-align:center;font-size:var(--text-sm)}
        .forgot a{color:var(--color-primary)}
        .forgot a:focus-visible{outline:2px solid var(--color-focus);outline-offset:2px}
        .error{margin:0 0 var(--space-4);padding:var(--space-3) var(--space-4);border:1px solid var(--color-danger-border);
        border-left:4px solid var(--color-danger);border-radius:var(--radius-sm);background:var(--color-danger-subtle);
        color:var(--color-danger);font-size:var(--text-sm)}
        @media (prefers-reduced-motion:reduce){*{transition-duration:0ms!important;animation-duration:0ms!important}}
        """;

    // The same stylesheet and script as the password field component of the web screens.
    private static readonly string _passwordStyles = ReadAsset("password-field.css").Replace("::deep ", string.Empty, StringComparison.Ordinal);
    private static readonly string _passwordScript = ReadAsset("password-visibility.js");
    private static readonly string _defaultTokens = ReadAsset("default-tokens.css");

    private readonly string? _favicon = options.Page.FaviconSvg is { } svg ? "data:image/svg+xml," + Uri.EscapeDataString(svg) : null;

    /// <summary>Renders the sign-in page. <paramref name="error"/> is shown as an alert and HTML-encoded.</summary>
    public string Render(string antiforgeryToken, string? returnUrl, string? error, string? recoveryUrl)
    {
        // The Web base address is the configured public base URL the recovery link is built from (never request headers).
        var webBase = recoveryUrl is not null && recoveryUrl.EndsWith(emails.PasswordResetPath, StringComparison.Ordinal)
            ? WebUtility.HtmlEncode(recoveryUrl[..^emails.PasswordResetPath.Length])
            : null;
        var builder = new StringBuilder();
        builder.Append("<!DOCTYPE html><html lang=\"").Append(Text(AuthTextKeys.Language)).Append("\"><head><meta charset=\"utf-8\">");
        builder.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>").Append(Encode(texts.Format(AuthTextKeys.SignInTitle, options.ProductName))).Append("</title>");
        if (_favicon is not null)
        {
            builder.Append("<link rel=\"icon\" href=\"").Append(_favicon).Append("\">");
        }

        builder.Append("<script>").Append(AuthPageScripts.Initialize(options.Page.ThemeStorageKey)).Append("</script>");
        builder.Append("<style>").Append(options.Page.HeadStyles ?? _defaultTokens).Append(_styles).Append(_passwordStyles).Append("</style></head><body>");
        builder.Append("<main><div class=\"top\">");
        if (webBase is not null)
        {
            builder.Append("<a class=\"brand\" href=\"").Append(webBase).Append("/\" aria-label=\"").Append(Encode(texts.Format(AuthTextKeys.SignInHome, options.ProductName))).Append("\">").Append(options.Page.LogoHtml ?? Encode(options.ProductName)).Append("</a>");
        }
        else
        {
            builder.Append("<div class=\"brand\">").Append(options.Page.LogoHtml ?? Encode(options.ProductName)).Append("</div>");
        }

        builder.Append($"""
            <button type="button" class="theme-toggle" data-theme-toggle aria-pressed="false" aria-label="{Text(AuthTextKeys.SignInTheme)}">
              <svg class="theme-moon" viewBox="0 0 24 24" aria-hidden="true"><path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/></svg>
              <svg class="theme-sun" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>
            </button></div>
            """);
        builder.Append("<h1>").Append(Text(AuthTextKeys.SignInHeading)).Append("</h1><p class=\"sub\">").Append(options.Page.Subtitle is { } subtitle ? Encode(subtitle) : Text(AuthTextKeys.SignInSubtitle)).Append("</p>");
        if (error is not null)
        {
            builder.Append("<p class=\"error\" role=\"alert\">").Append(WebUtility.HtmlEncode(error)).Append("</p>");
        }

        builder.Append("<form method=\"post\">");
        builder.Append("<input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"").Append(WebUtility.HtmlEncode(antiforgeryToken)).Append("\">");
        builder.Append("<input type=\"hidden\" name=\"returnUrl\" value=\"").Append(WebUtility.HtmlEncode(returnUrl ?? "/")).Append("\">");
        builder.Append("<label for=\"email\">").Append(Text(AuthTextKeys.SignInEmail)).Append("</label><input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"username\" required autofocus>");
        builder.Append("<label for=\"password\">").Append(Text(AuthTextKeys.SignInPassword)).Append("</label><div class=\"password-field\"><input id=\"password\" name=\"password\" type=\"password\" autocomplete=\"current-password\" required>");
        builder.Append($"""
            <button type="button" class="password-toggle" data-password-toggle aria-controls="password" aria-pressed="false" aria-label="{Text(AuthTextKeys.PasswordShow)}">
              <svg class="password-eye-closed" viewBox="0 0 24 24" aria-hidden="true"><path d="M3 8 Q12 19 21 8 M5 10 L3 12 M8 12 L7 15 M12 13 V16 M16 12 L17 15 M19 10 L21 12"/></svg>
              <svg class="password-eye-open" viewBox="0 0 24 24" aria-hidden="true"><path d="M3 12 Q12 1 21 12"/><circle cx="12" cy="12" r="3.5"/></svg>
            </button></div>
            """);
        builder.Append("<button type=\"submit\">").Append(Text(AuthTextKeys.SignInSubmit)).Append("</button></form>");
        if (recoveryUrl is not null)
        {
            // Built from the configured public Web base URL, never from request headers.
            if (webBase is not null)
            {
                builder.Append("<p class=\"forgot\"><a href=\"").Append(webBase).Append(emails.RegisterPath).Append("\">").Append(Text(AuthTextKeys.SignInRegister)).Append("</a></p>");
            }

            builder.Append("<p class=\"forgot\"><a href=\"").Append(WebUtility.HtmlEncode(recoveryUrl)).Append("\">").Append(Text(AuthTextKeys.SignInForgot)).Append("</a></p>");
        }

        builder.Append("</main>");
        builder.Append("<script>").Append(AuthPageScripts.Toggle(options.Page.ThemeStorageKey)).Append(PasswordScript()).Append("</script></body></html>");
        return builder.ToString();
    }

    /// <summary>The script names the button in French; the names of the current language replace them.</summary>
    private string PasswordScript() => _passwordScript
        .Replace("\"Masquer le mot de passe\"", JsonSerializer.Serialize(texts[AuthTextKeys.PasswordHide]), StringComparison.Ordinal)
        .Replace("\"Afficher le mot de passe\"", JsonSerializer.Serialize(texts[AuthTextKeys.PasswordShow]), StringComparison.Ordinal);

    private string Text(string key) => Encode(texts[key]);

    /// <summary>Encodes what HTML requires in a text or a quoted attribute and leaves accented letters readable.</summary>
    private static string Encode(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal);

    private static string ReadAsset(string name)
    {
        using var stream = typeof(SignInPage).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded page asset: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
