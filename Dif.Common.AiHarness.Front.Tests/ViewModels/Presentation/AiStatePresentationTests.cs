using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.Presentation;

/// <summary>The wire state mapped to text keys and tones: each state has one text, an unknown value never leaks its raw form, and the tones repeat the text.</summary>
public sealed class AiStatePresentationTests
{
    [Fact]
    public void ProviderState_WhenNoConnection_ShouldBeNotConfiguredAndMuted()
    {
        var state = AiStatePresentation.ProviderState(null, null);

        Assert.Multiple(
            () => Assert.Equal("provider.state.notConfigured", state.Key),
            () => Assert.Equal(AiTone.Muted, state.Tone));
    }

    [Fact]
    public void ProviderState_WhenRevoked_ShouldBeDanger()
    {
        var state = AiStatePresentation.ProviderState(AiStatePresentationFixture.Revoked, null);

        Assert.Multiple(
            () => Assert.Equal("provider.state.revoked", state.Key),
            () => Assert.Equal(AiTone.Danger, state.Tone));
    }

    [Fact]
    public void ProviderState_WhenStatusUnknownAndModelIncompatible_ShouldReadTheModel()
    {
        var state = AiStatePresentation.ProviderState("Unexpected", AiStatePresentationFixture.Incompatible);

        Assert.Equal("provider.state.modelIncompatible", state.Key);
    }

    [Fact]
    public void ProviderState_WhenStatusUnknownAndModelNotTested_ShouldAskForATest()
    {
        var state = AiStatePresentation.ProviderState("Unexpected", AiStatePresentationFixture.NotTested);

        Assert.Multiple(
            () => Assert.Equal("provider.state.modelToTest", state.Key),
            () => Assert.Equal(AiTone.Warning, state.Tone));
    }

    [Fact]
    public void StartStep_WhenConnectionStates_ShouldOpenTheCardWhereTheConnectionCallsFor()
    {
        Assert.Multiple(
            () => Assert.Equal(1, AiStatePresentation.StartStep(null)),
            () => Assert.Equal(2, AiStatePresentation.StartStep(AiTestData.Connection(status: AiStatePresentationFixture.Revoked))),
            () => Assert.Equal(3, AiStatePresentation.StartStep(AiTestData.Connection(status: "Connecting"))),
            () => Assert.Equal(4, AiStatePresentation.StartStep(AiTestData.Connection(status: AiStatePresentationFixture.Connected))));
    }

    [Fact]
    public void CompatibilityRank_WhenCompatibilities_ShouldPutCompatibleFirstAndIncompatibleLast()
    {
        Assert.Multiple(
            () => Assert.True(AiStatePresentation.CompatibilityRank(AiStatePresentationFixture.Compatible) < AiStatePresentation.CompatibilityRank(AiStatePresentationFixture.NotTested)),
            () => Assert.True(AiStatePresentation.CompatibilityRank(AiStatePresentationFixture.NotTested) < AiStatePresentation.CompatibilityRank(AiStatePresentationFixture.Incompatible)));
    }

    [Fact]
    public void ActionStatusKey_WhenStatusUnknown_ShouldBeNull()
    {
        Assert.Multiple(
            () => Assert.Equal("confirm.status.succeeded", AiStatePresentation.ActionStatusKey("Succeeded")),
            () => Assert.Null(AiStatePresentation.ActionStatusKey("Unexpected")));
    }

    [Fact]
    public void McpStateKey_WhenStateUnknown_ShouldBeTheUnknownText()
    {
        Assert.Multiple(
            () => Assert.Equal("mcp.state.expired", AiStatePresentation.McpStateKey(AiStatePresentationFixture.Expired)),
            () => Assert.Equal("mcp.state.unknown", AiStatePresentation.McpStateKey("Unexpected")));
    }

    [Fact]
    public void McpCanRevoke_WhenStateRevokedOrExpired_ShouldBeFalse()
    {
        Assert.Multiple(
            () => Assert.True(AiStatePresentation.McpCanRevoke(AiStatePresentationFixture.Connected)),
            () => Assert.False(AiStatePresentation.McpCanRevoke(AiStatePresentationFixture.Revoked)),
            () => Assert.False(AiStatePresentation.McpCanRevoke(AiStatePresentationFixture.Expired)));
    }

    [Fact]
    public void LocalStateSeverity_WhenStateNeedsAction_ShouldBeAnError()
    {
        Assert.Multiple(
            () => Assert.Equal(AiNoticeSeverity.Error, AiStatePresentation.LocalStateSeverity("ModelMissing")),
            () => Assert.Equal(AiNoticeSeverity.Error, AiStatePresentation.LocalStateSeverity(null)),
            () => Assert.Equal(AiNoticeSeverity.Info, AiStatePresentation.LocalStateSeverity("Ready")),
            () => Assert.Equal(AiNoticeSeverity.Info, AiStatePresentation.LocalStateSeverity("Loading")));
    }

    [Fact]
    public void TurnStateKey_WhenCompleted_ShouldHaveNoNotice()
    {
        Assert.Multiple(
            () => Assert.Null(AiStatePresentation.TurnStateKey("completed")),
            () => Assert.Equal("chat.turn.stopped", AiStatePresentation.TurnStateKey("stopped")));
    }

    [Fact]
    public void LevelAndDecisionKeys_WhenWireNames_ShouldBeCamelCasedUnderTheirPrefix()
    {
        Assert.Multiple(
            () => Assert.Equal("level.transmit", AiStatePresentation.LevelKey("Transmit")),
            () => Assert.Equal("decision.requireConfirmation", AiStatePresentation.DecisionKey("RequireConfirmation")));
    }

    [Fact]
    public void SeverityAndSourceKeys_WhenUnknownValues_ShouldFallBackToTheSafeTexts()
    {
        Assert.Multiple(
            () => Assert.Equal("finding.severity.info", AiStatePresentation.SeverityKey("unknown")),
            () => Assert.Equal("finding.source.server", AiStatePresentation.FindingSourceKey("unknown")));
    }
}
