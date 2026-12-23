namespace Dif.Common.Emailing.Infrastructure.Templates;

using Dif.Common.Emailing.Application;
using Microsoft.Extensions.Diagnostics.HealthChecks;

/// <summary>Unhealthy while the catalog is invalid or unreadable. The description carries no content or paths.</summary>
public sealed class EmailCatalogHealthCheck(IEmailTemplateCatalog catalog) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var result = catalog.Current.IsSuccess
            ? HealthCheckResult.Healthy("The email template catalog is valid.")
            : HealthCheckResult.Unhealthy("The email template catalog is invalid or unavailable.");
        return Task.FromResult(result);
    }
}
