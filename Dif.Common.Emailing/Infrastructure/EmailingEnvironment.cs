namespace Dif.Common.Emailing.Infrastructure;

using Dif.Common.Emailing.Application;
using Microsoft.Extensions.Hosting;

/// <summary>Local means <c>Development</c> or one of the environments the host declared in <see cref="EmailingOptions.LocalEnvironments"/>.</summary>
public sealed class EmailingEnvironment(IHostEnvironment environment, EmailingOptions options) : IEmailingEnvironment
{
    public bool IsDevelopment => IsLocal(environment, options.LocalEnvironments);

    public static bool IsLocal(IHostEnvironment environment, IEnumerable<string> localEnvironments) =>
        environment.IsDevelopment()
        || localEnvironments.Contains(environment.EnvironmentName, StringComparer.OrdinalIgnoreCase);
}
