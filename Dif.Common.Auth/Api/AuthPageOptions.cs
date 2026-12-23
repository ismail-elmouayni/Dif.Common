namespace Dif.Common.Auth.Api;

/// <summary>The look of the sign-in page. Every value is inserted in the page as is, so it must come from the host and never from a request.</summary>
public sealed class AuthPageOptions
{
    /// <summary>CSS placed before the styles of the page: the values of its custom properties and the fonts. Null uses neutral values.</summary>
    public string? HeadStyles { get; set; }

    /// <summary>The logo, usually an inline SVG. Null shows the product name.</summary>
    public string? LogoHtml { get; set; }

    /// <summary>The SVG source of the browser icon.</summary>
    public string? FaviconSvg { get; set; }

    /// <summary>The browser storage key of the theme choice.</summary>
    public string ThemeStorageKey { get; set; } = "auth-theme";

    /// <summary>The sentence below the heading. Null uses the package text.</summary>
    public string? Subtitle { get; set; }
}
