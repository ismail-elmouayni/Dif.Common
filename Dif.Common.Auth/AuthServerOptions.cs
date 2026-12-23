namespace Dif.Common.Auth;

using Dif.Common.Auth.Api;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Contracts.Texts;
using Microsoft.Extensions.DependencyInjection;

/// <summary>What a host decides about its authorization server.</summary>
public sealed class AuthServerOptions
{
    /// <summary>The product name shown on the sign-in page. Mandatory.</summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>The authorization policy of the change-password and sign-out routes. Null accepts any authenticated user.</summary>
    public string? AccountPolicy { get; set; }

    /// <summary>The roles created at start. Nobody receives a role automatically.</summary>
    public IList<string> Roles { get; } = [];

    public AuthClients Clients { get; } = new();

    /// <summary>The scopes of the host, advertised after the standard ones.</summary>
    public IList<string> Scopes { get; } = [];

    /// <summary>The resources (RFC 8707) a client may ask a token for.</summary>
    public IList<string> Resources { get; } = [];

    /// <summary>The signing and encryption keys. The host must choose one of the two ways.</summary>
    public AuthServerKeys Keys { get; } = new();

    public AuthEmailOptions Emails { get; } = new();

    /// <summary>The look of the sign-in page.</summary>
    public AuthPageOptions Page { get; set; } = new();

    public AuthTextOptions Texts { get; } = new();

    internal IList<Action<OpenIddictServerBuilder>> ServerCallbacks { get; } = [];

    /// <summary>
    /// Extends the authorization server, for example with discovery metadata or token checks. The callbacks run after the registrations of the
    /// package, so a token check of the host runs after the refusal of inactive accounts.
    /// </summary>
    public void ConfigureServer(Action<OpenIddictServerBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ServerCallbacks.Add(configure);
    }

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(ProductName))
        {
            throw new InvalidOperationException($"{nameof(AuthServerOptions)}.{nameof(ProductName)} is required.");
        }

        if (!Keys.IsChosen)
        {
            throw new InvalidOperationException(
                $"{nameof(AuthServerOptions)}.{nameof(Keys)}: call {nameof(AuthServerKeys.Use)} with persistent certificates, "
                + $"or {nameof(AuthServerKeys.UseTemporary)} to accept that every token ends at each restart.");
        }
    }
}
