using Dif.Common.AiHarness.Client.Session;

namespace Dif.Common.AiHarness.Front.Tests.Session;

/// <summary>Owns the construction of the panel state and counts its change notifications.</summary>
public sealed class AiChatSessionFixture
{
    public AiChatSessionScenario CreateSession() => new(new AiChatSession());
}

/// <summary>The fluent scenario of the panel state: <c>With…</c> arranges, the action methods run one change and count the notifications.</summary>
public sealed class AiChatSessionScenario(AiChatSession session)
{
    private int _changes;

    public AiChatSession Session { get; } = session;

    public int Changes => _changes;

    public AiChatSessionScenario WithOpenPanel()
    {
        Session.Open();
        return this;
    }

    public AiChatSessionScenario WithTenant(Guid tenantId)
    {
        Session.SetTenant(tenantId);
        return this;
    }

    /// <summary>Subscribes the change counter; the notifications of the arrangement are not counted.</summary>
    public AiChatSessionScenario Observe()
    {
        Session.Changed += () => _changes++;
        return this;
    }

    public AiChatSessionScenario ToggleTwice()
    {
        Session.Toggle();
        Session.Toggle();
        return this;
    }

    public AiChatSessionScenario SetTenant(Guid? tenantId)
    {
        Session.SetTenant(tenantId);
        return this;
    }

    public AiChatSessionScenario SetPendingCount(int count)
    {
        Session.SetPendingCount(count);
        return this;
    }
}
