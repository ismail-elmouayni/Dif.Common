namespace Dif.Common.Auth.Tests.Api;

using System.Text.RegularExpressions;
using Dif.Common.Auth.Api;
using Dif.Common.Auth.Tests.Support;

/// <summary>
/// Markup and style contract of the API-rendered sign-in page. The form, field names, hidden inputs and
/// French copy are preserved byte for byte; the restyle is presentation only.
/// </summary>
public class SignInPageTests
{
    private const string _token = "antiforgery-token-value";
    private const string _recoveryUrl = "https://localhost:5103/password-reset";
    private const string _invalidCredentialsMessage = "Adresse e-mail ou mot de passe incorrect, ou compte pas encore confirmé.";

    private readonly SignInPage _page = SignInPages.Product();

    private static readonly Regex _styleBlock = new(
        @"(?<sel>:root,\s*\[data-theme=""light""\]|\[data-theme=""dark""\])\s*\{(?<body>[^}]*)\}",
        RegexOptions.Compiled);

    private static readonly Regex _declaration = new(@"(?<name>[\w-]+)\s*:\s*(?<value>[^;]+);", RegexOptions.Compiled);

    [Fact]
    public void Render_WhenRecoveryUrlConfigured_ShouldOfferForgotPasswordLinkWithEncodedHref()
    {
        // Arrange
        const string recovery = "https://app.example.test/password-reset?x=1&y=\"2\"";

        // Act
        var html = _page.Render(_token, "/", null, recovery);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("<a href=\"https://app.example.test/password-reset?x=1&amp;y=&quot;2&quot;\">Mot de passe oublie ?</a>", html),
            () => Assert.True(html.IndexOf("Mot de passe oublie", StringComparison.Ordinal) > html.IndexOf("</form>", StringComparison.Ordinal)));
    }

    [Fact]
    public void Render_WhenRecoveryUrlNotConfigured_ShouldOmitForgotPasswordLink()
    {
        // Act
        var html = _page.Render(_token, "/", null, null);

        // Assert
        Assert.DoesNotContain("Mot de passe oublie", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ShouldOfferAnAccessibleNonSubmittingPasswordToggle()
    {
        var html = _page.Render(_token, "/", null, _recoveryUrl);

        Assert.Multiple(
            () => Assert.Contains("""<button type="button" class="password-toggle" data-password-toggle aria-controls="password" aria-pressed="false" aria-label="Afficher le mot de passe">""", html),
            () => Assert.Contains("""input.type = visible ? "text" : "password";""", html),
            () => Assert.Contains("Masquer le mot de passe", html));
    }

    [Fact]
    public void Render_ShouldSizeAndStrokeTheInlinePasswordIcons()
    {
        var html = _page.Render(_token, "/", null, _recoveryUrl);
        var iconStyles = Regex.Match(html, @"\.password-toggle\s*>\s*svg\s*\{(?<body>[^}]*)\}").Groups["body"].Value;

        Assert.Multiple(
            () => Assert.Matches(@"width:\s*1\.5rem;", iconStyles),
            () => Assert.Matches(@"height:\s*1\.5rem;", iconStyles),
            () => Assert.Matches(@"fill:\s*none;", iconStyles),
            () => Assert.Matches(@"stroke:\s*currentColor;", iconStyles),
            () => Assert.Matches(@"stroke-width:\s*1\.8;", iconStyles));
    }

    [Fact]
    public void Render_WhenNoError_ShouldKeepFormMarkupAndFrenchCopy()
    {
        // Arrange
        // Act
        var html = _page.Render(_token, "/dashboard", null, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("<html lang=\"fr\">", html),
            () => Assert.Contains("<title>Connexion — Compta.AI</title>", html),
            () => Assert.Contains("<form method=\"post\">", html),
            () => Assert.DoesNotMatch(@"<form[^>]*\baction=", html),
            () => Assert.Contains("<input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"antiforgery-token-value\">", html),
            () => Assert.Contains("<input type=\"hidden\" name=\"returnUrl\" value=\"/dashboard\">", html),
            () => Assert.Contains("<h1>Connexion</h1>", html),
            () => Assert.Contains("Accédez à la comptabilité de vos sociétés.", html),
            () => Assert.Contains("<label for=\"email\">Adresse e-mail</label>", html),
            () => Assert.Contains("<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"username\" required autofocus>", html),
            () => Assert.Contains("<label for=\"password\">Mot de passe</label>", html),
            () => Assert.Contains("<input id=\"password\" name=\"password\" type=\"password\" autocomplete=\"current-password\" required>", html),
            () => Assert.Contains("<button type=\"submit\">Se connecter</button>", html),
            () => Assert.DoesNotContain("role=\"alert\"", html));
    }

    [Fact]
    public void Render_WhenNoReturnUrl_ShouldDefaultHiddenReturnUrlToRoot()
    {
        // Arrange
        // Act
        var html = _page.Render(_token, null, null, _recoveryUrl);

        // Assert
        Assert.Contains("<input type=\"hidden\" name=\"returnUrl\" value=\"/\">", html);
    }

    [Fact]
    public void Render_WhenErrorMessage_ShouldRenderAlertParagraphWithEncodedText()
    {
        // Arrange
        const string hostile = "<script>alert('x')</script> & \"mot\"";

        // Act
        var withMessage = _page.Render(_token, "/", _invalidCredentialsMessage, _recoveryUrl);
        var withHostile = _page.Render(_token, "/", hostile, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Contains($"<p class=\"error\" role=\"alert\">{System.Net.WebUtility.HtmlEncode(_invalidCredentialsMessage)}</p>", withMessage),
            () => Assert.DoesNotContain("<script>alert('x')", withHostile),
            () => Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt; &amp; &quot;mot&quot;", withHostile));
    }

    [Fact]
    public void Render_ShouldPlaceThemeScriptBeforeStyle()
    {
        // Arrange
        // Act
        var html = _page.Render(_token, "/", null, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("<script>", html),
            () => Assert.True(
                html.IndexOf("<script>", StringComparison.Ordinal) < html.IndexOf("<style>", StringComparison.Ordinal),
                "theme script must precede the inline style"),
            () => Assert.DoesNotMatch(@"<script[^>]*\bsrc=", html),
            () => Assert.Contains("dif-theme", html),
            () => Assert.Contains("prefers-color-scheme", html));
    }

    [Fact]
    public void Render_ShouldDeclareBothThemeBlocksWithColorScheme()
    {
        // Arrange
        // Act
        var html = _page.Render(_token, "/", null, _recoveryUrl);
        var light = ReadBlock(html, "light");
        var dark = ReadBlock(html, "dark");

        // Assert
        Assert.Multiple(
            () => Assert.NotEmpty(light),
            () => Assert.NotEmpty(dark),
            () => Assert.Equal("light", light["color-scheme"]),
            () => Assert.Equal("dark", dark["color-scheme"]));
    }

    [Fact]
    public void Render_ShouldNotReferenceExternalResourcesOrBackdropFilter()
    {
        // Arrange
        // Act
        var html = _page.Render(_token, "/", null, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotMatch(@"\b(src|action)\s*=\s*[""']?https?://", html),
            () => Assert.DoesNotMatch(@"<link[^>]*\bhref\s*=\s*[""']?https?://", html),
            () => Assert.DoesNotMatch(@"url\(\s*[""']?https?://", html),
            () => Assert.DoesNotMatch(@"@import", html),
            () => Assert.DoesNotContain("<link rel=\"stylesheet\"", html),
            () => Assert.DoesNotContain("backdrop-filter", html));
    }

    [Fact]
    public void Render_ShouldRenderThemeToggleWithAccessibleNameAndPressedState()
    {
        // Arrange
        // Act
        var html = _page.Render(_token, "/", null, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Matches(@"<button[^>]*\bdata-theme-toggle\b[^>]*\baria-pressed=""(true|false)""[^>]*\baria-label=""Thème sombre""", html));
    }

    [Fact]
    public void Render_WhenProductSuppliesLogoAndIcon_ShouldShowThemInline()
    {
        // Arrange
        var page = SignInPages.Create("Sample App", "fr", new AuthPageOptions
        {
            LogoHtml = "<svg id=\"logo\"></svg>",
            FaviconSvg = "<svg id='icon'/>",
            HeadStyles = ":root{--color-bg:#123456}",
        });

        // Act
        var html = page.Render(_token, "/", null, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("<a class=\"brand\" href=\"https://localhost:5103/\" aria-label=\"Sample App, retour à l'accueil\"><svg id=\"logo\"></svg></a>", html),
            () => Assert.Contains("<link rel=\"icon\" href=\"data:image/svg+xml,%3Csvg%20id%3D%27icon%27%2F%3E\">", html),
            () => Assert.Contains("<style>:root{--color-bg:#123456}", html));
    }

    [Fact]
    public void Render_WhenProductSuppliesNothing_ShouldDefineEveryStyleValueItUses()
    {
        // Arrange
        var html = SignInPages.Create("Sample App", "fr", new AuthPageOptions()).Render(_token, "/", null, null);

        // Act
        var used = Regex.Matches(html, @"var\((--[\w-]+)\)").Select(match => match.Groups[1].Value).Distinct().ToList();
        var light = ReadBlock(html, "light");

        // Assert
        Assert.Multiple(
            () => Assert.NotEmpty(used),
            () => Assert.All(used, name => Assert.Contains(name + ":", html)),
            () => Assert.NotEmpty(light),
            () => Assert.Contains("<div class=\"brand\">Sample App</div>", html),
            () => Assert.DoesNotContain("rel=\"icon\"", html));
    }

    [Fact]
    public void Render_WhenLanguageIsEnglish_ShouldTranslateEveryTextOfThePage()
    {
        // Act
        var html = SignInPages.Create("A <b> & \"c\"", "en", new AuthPageOptions()).Render(_token, "/", null, _recoveryUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Contains("<html lang=\"en\">", html),
            () => Assert.Contains("<title>Sign in — A &lt;b&gt; &amp; &quot;c&quot;</title>", html),
            () => Assert.Contains("<button type=\"submit\">Sign in</button>", html),
            () => Assert.Contains("\"Hide the password\"", html),
            () => Assert.DoesNotContain("Mot de passe", html, StringComparison.OrdinalIgnoreCase),
            () => Assert.DoesNotContain("mot de passe", html));
    }

    private static Dictionary<string, string> ReadBlock(string html, string theme)
    {
        var style = Regex.Match(html, @"<style>(?<css>.*?)</style>", RegexOptions.Singleline);
        Assert.True(style.Success, "inline <style> missing");

        var css = Regex.Replace(style.Groups["css"].Value, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match block in _styleBlock.Matches(css))
        {
            var isLight = block.Groups["sel"].Value.Contains("light", StringComparison.Ordinal);
            if (isLight != (theme == "light"))
            {
                continue;
            }

            foreach (Match declaration in _declaration.Matches(block.Groups["body"].Value))
            {
                result[declaration.Groups["name"].Value] = Normalise(declaration.Groups["value"].Value);
            }
        }

        return result;
    }

    private static string Normalise(string value) => Regex.Replace(value.Trim(), @"\s+", " ");
}
