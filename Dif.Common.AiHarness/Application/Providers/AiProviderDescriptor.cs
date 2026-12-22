using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>What the harness knows about a provider: its identifier, its display name and how it authenticates.</summary>
public sealed record AiProviderDescriptor(AiProviderId Id, string DisplayName, AiProviderAuthMode AuthMode);

/// <summary>One registered provider: its descriptor and how its adapter is added to the container.</summary>
public sealed record AiProviderRegistration(AiProviderDescriptor Descriptor, Action<IServiceCollection> RegisterAdapter);

/// <summary>
/// The providers declared by the host. Built-in providers are added with their extension methods; a custom provider is added with
/// <see cref="Add{TAdapter}"/> without any change to the package.
/// </summary>
public sealed class AiProviderRegistrations
{
    private readonly List<AiProviderRegistration> _items = [];

    public IReadOnlyList<AiProviderRegistration> Items => _items;

    /// <summary>Adds a provider whose adapter is the given type, resolved as <c>IAiProviderAdapter</c>.</summary>
    public AiProviderRegistrations Add<TAdapter>(AiProviderDescriptor descriptor)
        where TAdapter : class, IAiProviderAdapter
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return Register(descriptor, services => services.AddSingleton<IAiProviderAdapter, TAdapter>());
    }

    /// <summary>Adds a provider with a custom registration of its adapter.</summary>
    public AiProviderRegistrations Register(AiProviderDescriptor descriptor, Action<IServiceCollection> registerAdapter)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(registerAdapter);
        if (_items.Any(item => item.Descriptor.Id.Equals(descriptor.Id)))
        {
            throw new ArgumentException($"The provider {descriptor.Id} is registered twice.", nameof(descriptor));
        }

        _items.Add(new AiProviderRegistration(descriptor, registerAdapter));
        return this;
    }
}
