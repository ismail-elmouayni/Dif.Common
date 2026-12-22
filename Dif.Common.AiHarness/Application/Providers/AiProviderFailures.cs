using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// Maps a failed provider call to a safe message for the user. The provider body and the key are never copied. There is never a fallback to another
/// provider.
/// </summary>
public static class AiProviderFailures
{
    public static ValidationError Map(AiProviderException exception, string propertyName) => new(Message(exception.Kind), propertyName);

    public static string Message(AiProviderErrorKind kind) => AiServerTexts.Get(kind switch
    {
        AiProviderErrorKind.Auth => "Provider.Auth",
        AiProviderErrorKind.ModelNotFound => "Provider.ModelNotFound",
        AiProviderErrorKind.RateLimited => "Provider.RateLimited",
        AiProviderErrorKind.Overloaded => "Provider.Overloaded",
        AiProviderErrorKind.Timeout => "Provider.Timeout",
        AiProviderErrorKind.ContextExceeded => "Provider.ContextExceeded",
        _ => "Provider.Other",
    });
}
