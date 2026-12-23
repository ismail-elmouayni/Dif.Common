namespace Dif.Common.Auth.Web;

using Dif.Common.Auth.Contracts.Texts;
using Microsoft.AspNetCore.Components;

/// <summary>What a host chooses for its web session and account screens.</summary>
public sealed class AuthWebOptions
{
    /// <summary>The address of the authorization server. Null reads <see cref="AuthWebDefaults.AuthorityKey"/> from the configuration.</summary>
    public string? Authority { get; set; }

    /// <summary>The client identifier used when the configuration has no <see cref="AuthWebDefaults.ClientIdKey"/>.</summary>
    public string? ClientId { get; set; }

    /// <summary>The scopes of the sign-in. <c>offline_access</c> gives the refresh token the session needs.</summary>
    public IList<string> Scopes { get; } = ["openid", "profile", "email", "roles", "offline_access"];

    /// <summary>The page that shows <c>RegistrationView</c>.</summary>
    public string RegisterPath { get; set; } = "/register";

    /// <summary>The page that shows <c>PasswordResetRequestView</c>. No referrer is sent from this path and those below it.</summary>
    public string PasswordResetPath { get; set; } = "/password-reset";

    /// <summary>Language and host texts of the screens.</summary>
    public AuthTextOptions Texts { get; } = new();

    /// <summary>Draws an icon by its name (<see cref="AuthIcons"/>). Null uses the icons of the package.</summary>
    public RenderFragment<string>? IconTemplate { get; set; }
}

/// <summary>The icon names a host template receives. An icon is decorative and measures 1.5rem.</summary>
public static class AuthIcons
{
    public const string EyeClosed = "eye-closed";
    public const string EyeOpen = "eye-open";
}
