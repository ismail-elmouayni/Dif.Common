namespace Dif.Common.Emailing.Domain;

using FluentResults;

/// <summary>
/// The values substituted into a template. Keys are case-sensitive. The context is copied on creation, so later changes to the
/// source dictionary cannot alter a render. Values may contain secrets (links): never log the context.
/// </summary>
public sealed class EmailTemplateExecutionContext
{
    private readonly Dictionary<string, string> _values;

    private EmailTemplateExecutionContext(Dictionary<string, string> values) => _values = values;

    public IReadOnlyDictionary<string, string> Values => _values;

    public static Result<EmailTemplateExecutionContext> Create(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Trim() != key)
            {
                return Result.Fail<EmailTemplateExecutionContext>(EmailingErrors.Problem(EmailingErrors.KeyInvalid, "A context key is empty or padded with spaces."));
            }

            if (value is null)
            {
                return Result.Fail<EmailTemplateExecutionContext>(EmailingErrors.Problem(EmailingErrors.KeyInvalid, "A context value is missing."));
            }

            copy[key] = value;
        }

        return Result.Ok(new EmailTemplateExecutionContext(copy));
    }

    public override string ToString() => $"EmailTemplateExecutionContext {{ Keys = {_values.Count}, Values = <redacted> }}";
}
