using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.Presentation;

/// <summary>Owns the wire values the state mapping tests read, so each case names the state it expects.</summary>
public sealed class AiStatePresentationFixture
{
    public const string Revoked = "Revoked";

    public const string Connected = "Connected";

    public const string Compatible = AiNames.Compatibilities.Compatible;

    public const string Incompatible = AiNames.Compatibilities.Incompatible;

    public const string NotTested = AiNames.Compatibilities.NotTested;

    public const string Expired = AiNames.McpConnectionStates.Expired;
}
