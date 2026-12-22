using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public sealed class AiActionRecordFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public AiActionScenario Action() => new();
}

public sealed class AiActionScenario
{
    private AiPolicyDecision _decision = AiPolicyDecision.Allowed;
    private AiProviderId _provider = AiProviderId.Anthropic;
    private string? _declaredClientName;
    private AiEffectLevel _level = AiEffectLevel.Read;

    public AiActionScenario WithDecision(AiPolicyDecision decision)
    {
        _decision = decision;
        return this;
    }

    public AiActionScenario WithProvider(AiProviderId provider)
    {
        _provider = provider;
        return this;
    }

    public AiActionScenario WithDeclaredClientName(string? name)
    {
        _declaredClientName = name;
        return this;
    }

    public AiActionScenario WithLevel(AiEffectLevel level)
    {
        _level = level;
        return this;
    }

    public AiActionRecord Propose() => AiActionRecord.Propose(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        _provider,
        "model-a",
        "list_items",
        _level,
        "{}",
        "summary",
        "hash",
        _decision,
        Guid.NewGuid(),
        AiActionRecordFixture.Now,
        _declaredClientName);

    public AiActionRecord AwaitingConfirmation(DateTimeOffset expiresAt)
    {
        var action = Propose();
        var result = action.RequestConfirmation("target-hash", "{}", expiresAt);
        if (result.IsFailed)
        {
            throw new InvalidOperationException("The confirmation could not be requested.");
        }

        return action;
    }
}
