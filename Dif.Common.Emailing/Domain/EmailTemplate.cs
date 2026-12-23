namespace Dif.Common.Emailing.Domain;

using System.Text.RegularExpressions;
using FluentResults;

/// <summary>
/// One transactional email: subject, text and HTML bodies and the keys they may use. Immutable: <see cref="WithContent"/> returns
/// a new instance with the next version. Rendering is pure (no I/O, no sending) and deterministic.
/// </summary>
public sealed class EmailTemplate
{
    private static readonly Regex _lineBreak = new("[\r\n]", RegexOptions.CultureInvariant);

    private static readonly string[] _credentialMarkers = ["password=", "passwd=", "secret=", "api_key=", "apikey="];

    private readonly EmailTemplateDefinition _definition;

    private EmailTemplate(
        EmailTemplateDefinition definition,
        string name,
        string subject,
        string textBody,
        string htmlBody,
        IReadOnlyList<string> requiredKeys,
        int version)
    {
        _definition = definition;
        Name = name;
        Subject = subject;
        TextBody = textBody;
        HtmlBody = htmlBody;
        RequiredKeys = requiredKeys;
        Version = version;
    }

    public string Id => _definition.Id;

    public string Name { get; }

    public string Subject { get; }

    public string TextBody { get; }

    public string HtmlBody { get; }

    public IReadOnlyList<string> RequiredKeys { get; }

    public int Version { get; }

    /// <summary>
    /// Validates and builds a template of the host. An identifier that is not in <paramref name="definitions"/> is refused. The first failing
    /// rule is returned, so the error order is stable.
    /// </summary>
    public static Result<EmailTemplate> Create(
        EmailTemplateDefinitions definitions,
        string id,
        string name,
        string subject,
        string textBody,
        string htmlBody,
        IReadOnlyList<string> requiredKeys,
        int version)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(requiredKeys);

        var definition = definitions.Find(id);
        return definition is null
            ? Fail<EmailTemplate>(EmailingErrors.UnknownTemplateId, "The template identifier is not one of the supported templates.", nameof(Id))
            : Create(definition, name, subject, textBody, htmlBody, requiredKeys, version);
    }

    /// <summary>A new version of this template with the given content; this instance is not changed.</summary>
    public Result<EmailTemplate> WithContent(string name, string subject, string textBody, string htmlBody, IReadOnlyList<string> requiredKeys)
    {
        ArgumentNullException.ThrowIfNull(requiredKeys);
        return Create(_definition, name, subject, textBody, htmlBody, requiredKeys, Version + 1);
    }

    private static Result<EmailTemplate> Create(
        EmailTemplateDefinition definition,
        string name,
        string subject,
        string textBody,
        string htmlBody,
        IReadOnlyList<string> requiredKeys,
        int version)
    {
        if (version < 1)
        {
            return Fail<EmailTemplate>(EmailingErrors.VersionInvalid, "The template version must be a positive integer.", nameof(Version));
        }

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(textBody) || string.IsNullOrWhiteSpace(htmlBody))
        {
            return Fail<EmailTemplate>(EmailingErrors.ContentRequired, "The name, subject and both bodies are required.");
        }

        // Applied to every stored field, so a credential-like value can never be persisted by an update or reloaded at startup.
        if (new[] { name, subject, textBody, htmlBody }.Any(ContainsCredentialMarker))
        {
            return Fail<EmailTemplate>(EmailingErrors.SecretDetected, "The content contains a credential-like value and cannot be stored.");
        }

        var declared = new List<string>(requiredKeys.Count);
        foreach (var key in requiredKeys)
        {
            if (key is null || !TemplatePlaceholders.IsValidKey(key))
            {
                return Fail<EmailTemplate>(EmailingErrors.KeyInvalid, "A declared key is not a valid placeholder name.", nameof(RequiredKeys));
            }

            if (declared.Contains(key, StringComparer.Ordinal))
            {
                return Fail<EmailTemplate>(EmailingErrors.KeyInvalid, "A declared key is listed twice.", nameof(RequiredKeys));
            }

            declared.Add(key);
        }

        var subjectKeys = ScanOrFail(subject, out var subjectError);
        if (subjectError is not null)
        {
            return Result.Fail<EmailTemplate>(subjectError);
        }

        var textKeys = ScanOrFail(textBody, out var textError);
        if (textError is not null)
        {
            return Result.Fail<EmailTemplate>(textError);
        }

        var htmlKeys = ScanOrFail(htmlBody, out var htmlError);
        if (htmlError is not null)
        {
            return Result.Fail<EmailTemplate>(htmlError);
        }

        var used = subjectKeys.Concat(textKeys).Concat(htmlKeys).ToList();
        var undeclared = used.FirstOrDefault(key => !declared.Contains(key, StringComparer.Ordinal));
        if (undeclared is not null)
        {
            return Fail<EmailTemplate>(EmailingErrors.KeyUndeclared, $"The placeholder '{undeclared}' is not a declared key.");
        }

        var mandatory = definition.MandatoryKeys.FirstOrDefault(key => !declared.Contains(key, StringComparer.Ordinal));
        if (mandatory is not null)
        {
            return Fail<EmailTemplate>(EmailingErrors.MandatoryKeyMissing, $"The key '{mandatory}' is required for this template.", nameof(RequiredKeys));
        }

        var linkKey = definition.MandatoryLinkKeys.FirstOrDefault(key =>
            !textKeys.Contains(key, StringComparer.Ordinal) || !htmlKeys.Contains(key, StringComparer.Ordinal));
        if (linkKey is not null)
        {
            return Fail<EmailTemplate>(EmailingErrors.LinkPlaceholderMissing, $"The link '{linkKey}' must appear in the text and HTML bodies.");
        }

        var unused = declared.FirstOrDefault(key => !used.Contains(key, StringComparer.Ordinal));
        if (unused is not null)
        {
            return Fail<EmailTemplate>(EmailingErrors.KeyUnused, $"The declared key '{unused}' is not used by any part.", nameof(RequiredKeys));
        }

        return Result.Ok(new EmailTemplate(definition, name, subject, textBody, htmlBody, declared.AsReadOnly(), version));
    }

    /// <summary>
    /// Renders the subject and both bodies. Link values must be absolute http(s) URLs (https unless <paramref name="allowHttpLinks"/>),
    /// HTML parts encode every value, and a rendered subject with a line break is rejected to prevent header injection.
    /// </summary>
    public Result<RenderedEmail> Render(EmailTemplateExecutionContext context, bool allowHttpLinks)
    {
        ArgumentNullException.ThrowIfNull(context);

        var values = context.Values;
        var allowedKeys = RequiredKeys.Concat(_definition.OptionalKeys).ToHashSet(StringComparer.Ordinal);
        var undeclared = values.Keys.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault(key => !allowedKeys.Contains(key));
        if (undeclared is not null)
        {
            return Fail<RenderedEmail>(EmailingErrors.KeyUndeclared, $"The context key '{undeclared}' is not declared by the template.");
        }

        var missing = RequiredKeys.FirstOrDefault(key => !values.ContainsKey(key));
        if (missing is not null)
        {
            return Fail<RenderedEmail>(EmailingErrors.KeyMissing, $"The value for '{missing}' is missing.");
        }

        foreach (var linkKey in _definition.LinkKeys.Where(values.ContainsKey))
        {
            var linkError = ValidateLink(linkKey, values[linkKey], allowHttpLinks);
            if (linkError is not null)
            {
                return Result.Fail<RenderedEmail>(linkError);
            }
        }

        var subject = TemplatePlaceholders.Substitute(Subject, values, htmlEncode: false);
        if (subject.IsFailed)
        {
            return Result.Fail<RenderedEmail>(subject.Errors);
        }

        if (_lineBreak.IsMatch(subject.Value))
        {
            return Fail<RenderedEmail>(EmailingErrors.SubjectNewline, "The rendered subject must not contain a line break.");
        }

        var text = TemplatePlaceholders.Substitute(TextBody, values, htmlEncode: false);
        if (text.IsFailed)
        {
            return Result.Fail<RenderedEmail>(text.Errors);
        }

        var html = TemplatePlaceholders.Substitute(HtmlBody, values, htmlEncode: true);
        if (html.IsFailed)
        {
            return Result.Fail<RenderedEmail>(html.Errors);
        }

        return Result.Ok(new RenderedEmail(subject.Value, text.Value, html.Value));
    }

    public override string ToString() => $"EmailTemplate {{ Id = {Id}, Version = {Version} }}";

    private static bool ContainsCredentialMarker(string text) =>
        _credentialMarkers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<string> ScanOrFail(string text, out IError? error)
    {
        var scanned = TemplatePlaceholders.Scan(text);
        error = scanned.IsFailed ? scanned.Errors[0] : null;
        return scanned.IsSuccess ? scanned.Value : [];
    }

    private static Error? ValidateLink(string key, string value, bool allowHttpLinks)
    {
        var isAbsolute = Uri.TryCreate(value, UriKind.Absolute, out var uri);
        var allowedScheme = isAbsolute && (uri!.Scheme == Uri.UriSchemeHttps || (allowHttpLinks && uri.Scheme == Uri.UriSchemeHttp));
        if (!allowedScheme || uri!.Host.Length == 0)
        {
            return EmailingErrors.Problem(EmailingErrors.UrlInvalid, $"The link '{key}' must be an absolute {(allowHttpLinks ? "http(s)" : "https")} URL.");
        }

        return null;
    }

    private static Result<T> Fail<T>(string code, string message, string? propertyName = null) =>
        Result.Fail<T>(EmailingErrors.Problem(code, message, propertyName));
}
