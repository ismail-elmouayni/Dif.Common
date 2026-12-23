namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Domain;

/// <summary>What the host decides about emailing. The operational settings (server, catalog path, test API) stay in configuration.</summary>
public sealed class EmailingOptions
{
    /// <summary>The product name, used as sender name of the templated messages. Mandatory.</summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>
    /// Environments treated as local next to <c>Development</c>: http links, the loopback server and the test API are allowed there.
    /// </summary>
    public IList<string> LocalEnvironments { get; } = [];

    /// <summary>The authorization policy of the operator API. Mandatory when the API is enabled.</summary>
    public string? ApiPolicy { get; set; }

    /// <summary>The templates of the host, in catalog order.</summary>
    public EmailTemplateDefinitions Templates { get; } = new();

    /// <summary>
    /// Opens the catalog (JSON) written when no catalog file exists. Without it, a missing file makes the catalog unavailable.
    /// </summary>
    public Func<Stream>? SeedCatalog { get; set; }

    /// <summary>The template and values of the test email. Without it, the first declared template is sent with generic values.</summary>
    public TestEmailOptions? TestEmail { get; set; }
}

/// <summary>
/// The test email. <paramref name="Values"/> supplies synthetic values by key, from the services of the request; a link without a value
/// points to <c>example.invalid</c> and any other key is replaced by a fixed word. Never supply a real token or link.
/// </summary>
public sealed record TestEmailOptions(string TemplateId, Func<IServiceProvider, IReadOnlyDictionary<string, string>> Values);
