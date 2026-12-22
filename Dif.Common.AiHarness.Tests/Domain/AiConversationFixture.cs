using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public sealed class AiConversationFixture
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public AiConversationScenario Conversation() => new();
}

public sealed class AiConversationScenario
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private string _modelId = "model-a";

    public AiConversationScenario WithModel(string modelId)
    {
        _modelId = modelId;
        return this;
    }

    public AiConversation Build() =>
        AiConversation.Start(Guid.NewGuid(), _userId, _tenantId, AiProviderId.Anthropic, _modelId, AiConversationFixture.Now).Value;

    public Guid UserId => _userId;

    public Guid TenantId => _tenantId;
}
