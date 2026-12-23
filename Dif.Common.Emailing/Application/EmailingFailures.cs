namespace Dif.Common.Emailing.Application;

using Dif.Common.ResultExtensions.Errors;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// Maps coded domain and port errors to the Dif.Common error kinds the API turns into HTTP statuses. The stable code is kept in the
/// metadata of the mapped error, so tests and the API can still tell the cases apart.
/// </summary>
public static class EmailingFailures
{
    public static Result Fail(IEnumerable<IError> errors) => Result.Fail(errors.Select(Map));

    public static Result<T> Fail<T>(IEnumerable<IError> errors) => Result.Fail<T>(errors.Select(Map));

    public static IError Map(IError error)
    {
        var code = EmailingErrors.CodeOf(error);
        var mapped = code switch
        {
            EmailingErrors.TemplateNotFound => (IError)new NotFoundError(error.Message, "EmailTemplate", null),
            EmailingErrors.VersionConflict or EmailingErrors.ServerConflict => new ConflictError(error.Message, null),
            EmailingErrors.CatalogInvalid or EmailingErrors.CatalogUnavailable or EmailingErrors.CatalogWriteFailed
                or EmailingErrors.PasswordUnreadable or EmailingErrors.PasswordProtectionUnavailable or EmailingErrors.ServerNotConfigured or EmailingErrors.ServerWriteFailed
                or EmailingErrors.SmtpFailed => new ResultError(error.Message),
            _ => new ValidationError(error.Message, PropertyName(error)),
        };
        foreach (var (key, value) in error.Metadata)
        {
            mapped.Metadata[key] = value;
        }

        return mapped;
    }

    private static string? PropertyName(IError error) =>
        error.Metadata.TryGetValue(EmailingErrors.PropertyNameKey, out var name) ? name as string : null;
}
