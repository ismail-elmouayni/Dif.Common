namespace Dif.Common.Auth.Api;

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The per-address limits of the anonymous routes. ASP.NET Core has one global limiter: a host that has its own calls
/// <see cref="TryGetRecoveryPartition"/> first and <see cref="TryGetSharedPartition"/> after its own rules; a host without a limiter calls
/// <see cref="AuthRateLimiterExtensions.AddAuthRateLimiter"/>.
/// </summary>
public sealed class AuthRateLimits(IConfiguration configuration)
{
    public const string SharedPermitsKey = "Authentication:RateLimit:PermitsPerMinute";
    public const string ResetRequestPermitsKey = "Authentication:PasswordReset:RequestPermitsPerMinute";
    public const string ResetConfirmPermitsKey = "Authentication:PasswordReset:ConfirmPermitsPerMinute";

    private static readonly string[] _sharedPaths = ["/auth/register", "/auth/confirm-email", "/auth/password-reset", "/connect/token"];

    private readonly int _sharedPermits = configuration.GetValue(SharedPermitsKey, 20);
    private readonly int _resetRequestPermits = configuration.GetValue(ResetRequestPermitsKey, 5);
    private readonly int _resetConfirmPermits = configuration.GetValue(ResetConfirmPermitsKey, 10);

    /// <summary>The own budgets of the reset request and of the reset confirmation; false for any other request.</summary>
    public bool TryGetRecoveryPartition(HttpContext context, out RateLimitPartition<string> partition)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (IsPath(context, "/auth/password-reset/request"))
        {
            partition = PerMinute($"reset-request:{AddressOf(context)}", _resetRequestPermits);
            return true;
        }

        if (IsPath(context, "/auth/password-reset/confirm"))
        {
            partition = PerMinute($"reset-confirm:{AddressOf(context)}", _resetConfirmPermits);
            return true;
        }

        partition = default;
        return false;
    }

    /// <summary>The budget that registration, confirmation, sign-in and the token endpoint share; false for any other request.</summary>
    public bool TryGetSharedPartition(HttpContext context, out RateLimitPartition<string> partition)
    {
        ArgumentNullException.ThrowIfNull(context);
        var isSignIn = IsPath(context, ConnectEndpoints.LoginPath) && HttpMethods.IsPost(context.Request.Method);
        if (!isSignIn && !_sharedPaths.Any(path => IsPath(context, path)))
        {
            partition = default;
            return false;
        }

        partition = PerMinute(AddressOf(context), _sharedPermits);
        return true;
    }

    private static bool IsPath(HttpContext context, string path) => context.Request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase);

    private static string AddressOf(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static RateLimitPartition<string> PerMinute(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
}

public static class AuthRateLimiterExtensions
{
    /// <summary>
    /// Registers a global limiter with the authentication rules only (429). It refuses to replace a global limiter of the host; the host also
    /// calls <c>UseRateLimiter</c>.
    /// </summary>
    public static IServiceCollection AddAuthRateLimiter(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var limits = new AuthRateLimits(configuration);
        return services.AddRateLimiter(options =>
        {
            if (options.GlobalLimiter is not null)
            {
                throw new InvalidOperationException($"A global rate limiter is already registered: call the methods of {nameof(AuthRateLimits)} inside it.");
            }

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                limits.TryGetRecoveryPartition(context, out var recovery) ? recovery
                : limits.TryGetSharedPartition(context, out var shared) ? shared
                : RateLimitPartition.GetNoLimiter(string.Empty));
        });
    }
}
