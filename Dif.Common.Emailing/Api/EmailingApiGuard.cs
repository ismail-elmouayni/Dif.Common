namespace Dif.Common.Emailing.Api;

using Dif.Common.Emailing.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

/// <summary>The test-only operator API must never run outside the local environments: the host refuses to start instead of serving it.</summary>
public static class EmailingApiGuard
{
    public const string EnabledKey = "Emailing:TestApi:Enabled";

    /// <summary>
    /// Call it as the first line of the host, before any other start-up check. <see cref="ServiceCollectionExtensions.AddEmailing"/> and the
    /// mapping of the API repeat the check.
    /// </summary>
    public static void ThrowIfEnabledOutsideLocal(IConfiguration configuration, IHostEnvironment environment, IEnumerable<string> localEnvironments)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(localEnvironments);
        var local = localEnvironments.ToList();
        if (IsEnabled(configuration) && !EmailingEnvironment.IsLocal(environment, local))
        {
            throw new InvalidOperationException(
                $"{EnabledKey} must not be set outside the {string.Join(" or ", local.Prepend(Environments.Development))} environment.");
        }
    }

    internal static bool IsEnabled(IConfiguration configuration) => configuration.GetValue(EnabledKey, false);
}
