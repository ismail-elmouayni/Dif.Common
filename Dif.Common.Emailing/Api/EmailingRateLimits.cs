namespace Dif.Common.Emailing.Api;

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The per-address limit of the operator API (<c>Emailing:TestApi:PermitsPerMinute</c>, 10 by default). A host with a global limiter calls
/// <see cref="TryGetPartition"/> inside it, because ASP.NET Core has only one; a host without a limiter calls
/// <see cref="AddEmailingRateLimiter"/>.
/// </summary>
public sealed class EmailingRateLimits(IConfiguration configuration)
{
    public const string PermitsPerMinuteKey = "Emailing:TestApi:PermitsPerMinute";
    public const int DefaultPermitsPerMinute = 10;

    private readonly int _permitsPerMinute = configuration.GetValue(PermitsPerMinuteKey, DefaultPermitsPerMinute);

    /// <summary>The partition of a request to the operator API; false for any other request.</summary>
    /// <remarks>A global limiter runs before authentication, so the budget belongs to the client address and not to the operator.</remarks>
    public bool TryGetPartition(HttpContext context, out RateLimitPartition<string> partition)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Request.Path.StartsWithSegments(EmailingEndpoints.RoutePrefix, StringComparison.OrdinalIgnoreCase))
        {
            partition = default;
            return false;
        }

        var clientAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        partition = RateLimitPartition.GetFixedWindowLimiter($"emailing:{clientAddress}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = _permitsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
        return true;
    }
}

public static class EmailingRateLimiterExtensions
{
    /// <summary>
    /// Registers a global limiter with the emailing rule only (429). It refuses to replace a global limiter of the host; the host also calls
    /// <c>UseRateLimiter</c>.
    /// </summary>
    public static IServiceCollection AddEmailingRateLimiter(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var limits = new EmailingRateLimits(configuration);
        return services.AddRateLimiter(options =>
        {
            if (options.GlobalLimiter is not null)
            {
                throw new InvalidOperationException($"A global rate limiter is already registered: call {nameof(EmailingRateLimits)}.{nameof(EmailingRateLimits.TryGetPartition)} inside it.");
            }

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                limits.TryGetPartition(context, out var partition) ? partition : RateLimitPartition.GetNoLimiter(string.Empty));
        });
    }
}
