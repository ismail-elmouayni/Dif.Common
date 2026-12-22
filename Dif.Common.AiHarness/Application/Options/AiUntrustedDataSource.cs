namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// The source name written in the untrusted-data envelope of every tool result (<c>source</c>). The package default is <c>ai.harness</c>; a host sets its
/// own through <see cref="AiHarnessOptions.UntrustedDataSource"/>.
/// </summary>
public sealed record AiUntrustedDataSource(string Value)
{
    /// <summary>The package default source name.</summary>
    public const string DefaultValue = "ai.harness";

    public static AiUntrustedDataSource Default { get; } = new(DefaultValue);
}
