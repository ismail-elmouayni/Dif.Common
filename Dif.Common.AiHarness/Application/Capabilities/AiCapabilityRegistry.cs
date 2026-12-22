using System.Diagnostics.CodeAnalysis;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// The capabilities the assistant may call, built from the explicit registrations (no reflection). Construction fails when a registration is
/// incomplete: names must be unique and non-empty, every schema present, and validation or transmission must carry a snapshot and a verification.
/// </summary>
public sealed class AiCapabilityRegistry
{
    private const int _maxNameLength = 64;
    private readonly Dictionary<string, AiCapability> _byName;

    public AiCapabilityRegistry(IEnumerable<AiCapability> capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        var list = capabilities.ToList();
        var duplicates = list.GroupBy(capability => capability.Name, StringComparer.Ordinal).Where(group => group.Count() > 1).ToList();
        if (duplicates.Count > 0)
        {
            throw new ArgumentException($"Capability registered twice: {duplicates[0].Key}.", nameof(capabilities));
        }

        foreach (var capability in list)
        {
            Validate(capability);
        }

        _byName = list.ToDictionary(capability => capability.Name, StringComparer.Ordinal);
        All = list;
    }

    public IReadOnlyList<AiCapability> All { get; }

    public bool TryGet(string name, [MaybeNullWhen(false)] out AiCapability capability) =>
        _byName.TryGetValue(name, out capability);

    /// <summary>True when at least one capability is registered for the family and level, so the policy can offer a rule for it.</summary>
    public bool Supports(AiCapabilityFamily family, AiEffectLevel level) =>
        All.Any(capability => capability.Family.Equals(family) && capability.Level == level);

    private static void Validate(AiCapability capability)
    {
        if (string.IsNullOrWhiteSpace(capability.Name) || capability.Name.Length > _maxNameLength)
        {
            throw new ArgumentException($"A capability name is required ({_maxNameLength} characters at most).", nameof(capability));
        }

        if (capability.InputSchema.Count == 0 || capability.InputSchema["type"] is null)
        {
            throw new ArgumentException($"The capability {capability.Name} has no schema.", nameof(capability));
        }

        if (capability.Level is AiEffectLevel.Validate or AiEffectLevel.Transmit
            && (capability.SnapshotAsync is null || capability.VerifyAsync is null))
        {
            throw new ArgumentException($"The capability {capability.Name} must provide a snapshot and a verification.", nameof(capability));
        }
    }
}
