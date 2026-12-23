namespace Dif.Common.Auth.Application;

using FluentResults;

internal static class AuthErrors
{
    public static Error Unauthorized() => new Error("Authentication is required.").WithMetadata("ErrorType", "Unauthorized");
}
