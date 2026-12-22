using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.Tests.Application;

public sealed class AiCapabilityFixture
{
    public static readonly AiCapabilityFamily Reading = new("Reading");

    public AiCapabilityScenario Capability(string name = "list_items") => new(name);

    public AiArgumentsScenario Arguments(string json) => new(json);

    public AiSchemaValidationScenario Schema(JsonObject schema, string instanceJson) => new(schema, instanceJson);
}

/// <summary>Builds one capability registration. Defaults give a valid read capability.</summary>
public sealed class AiCapabilityScenario(string name)
{
    private AiEffectLevel _level = AiEffectLevel.Read;
    private bool _withSnapshot;
    private bool _withVerify;
    private JsonObject _schema = AiSchema.ForObject(AiSchemaField.Uuid("itemId", "Item identifier"));

    public AiCapabilityScenario AtLevel(AiEffectLevel level)
    {
        _level = level;
        return this;
    }

    public AiCapabilityScenario WithSnapshotAndVerification()
    {
        _withSnapshot = true;
        _withVerify = true;
        return this;
    }

    public AiCapabilityScenario WithEmptySchema()
    {
        _schema = new JsonObject();
        return this;
    }

    public AiCapability Build() => new(
        name,
        "A test capability",
        _schema,
        AiCapabilityFixture.Reading,
        _level,
        AiRequiredRight.Read,
        _ => Task.FromResult(Result.Ok<object>("done")),
        _withSnapshot ? _ => Task.FromResult(Result.Ok(new AiTargetSnapshot(null, [], [], []))) : null,
        _withVerify ? _ => Task.FromResult(new AiVerification(AiVerificationState.NotDone, "not done", [])) : null);

    public AiCapabilityRegistry BuildRegistry(params AiCapability[] others) => new([Build(), .. others]);
}

public sealed class AiArgumentsScenario(string json)
{
    public AiArguments Build() => new(JsonNode.Parse(json));
}

public sealed class AiSchemaValidationScenario(JsonObject schema, string instanceJson)
{
    public IReadOnlyList<string> Validate() => AiSchemaValidator.Validate(schema, JsonNode.Parse(instanceJson));
}
