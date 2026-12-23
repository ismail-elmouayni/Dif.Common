namespace Dif.Common.Emailing;

using Microsoft.Extensions.DependencyInjection;

/// <summary>The registration returned by <c>AddEmailing</c>, which a storage package extends.</summary>
public sealed class EmailingBuilder(IServiceCollection services)
{
    public IServiceCollection Services { get; } = services;
}
