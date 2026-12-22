using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Application.Connections;

/// <summary>Errors of the connection use cases. A missing connection is reported as not found for the caller only: nothing about other users is revealed.</summary>
public static class AiConnectionFailures
{
    public static NotFoundError ConnectionNotFound(AiProviderId provider) =>
        new(AiServerTexts.Get("Connection.NotFound"), "AiConnection", provider.Value);

    /// <summary>A provider the host did not declare. Checked before any other rule, because the provider's authentication mode is read from its registration.</summary>
    public static ValidationError UnknownProvider() =>
        new(AiServerTexts.Get("Connection.ProviderUnavailable"), "Provider");
}
