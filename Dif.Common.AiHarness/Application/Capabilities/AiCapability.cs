using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// A registered capability (MCP-compatible descriptor: name, description, JSON Schema). Nothing is exposed to the model without a registration.
/// <see cref="ExecuteAsync"/> wraps an existing query or command. <see cref="SnapshotAsync"/> and <see cref="VerifyAsync"/> are mandatory for
/// <see cref="AiEffectLevel.Validate"/> and <see cref="AiEffectLevel.Transmit"/>. <see cref="ChecksReview"/> is true when the host runs its review on
/// the confirmation. <see cref="StoreTargetRefId"/> stores the first target of the snapshot as the action target (<c>TargetRefId</c>, used to list the pending
/// confirmations of an object); it is off by default, so only the capabilities that opt in are listed by target.
/// </summary>
public sealed record AiCapability(
    string Name,
    string Description,
    JsonObject InputSchema,
    AiCapabilityFamily Family,
    AiEffectLevel Level,
    AiRequiredRight Right,
    Func<AiCapabilityCall, Task<Result<object>>> ExecuteAsync,
    Func<AiCapabilityCall, Task<Result<AiTargetSnapshot>>>? SnapshotAsync = null,
    Func<AiCapabilityCall, Task<AiVerification>>? VerifyAsync = null,
    AiToolExposure Exposure = AiToolExposure.Chat,
    bool ChecksReview = false,
    Func<object, string>? SummarizeResult = null,
    bool StoreTargetRefId = false);
