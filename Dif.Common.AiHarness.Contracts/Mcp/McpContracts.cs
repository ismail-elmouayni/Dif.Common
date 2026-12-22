using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dif.Common.AiHarness.Contracts.Mcp;

/// <summary>
/// One external client connection of a member. <see cref="State"/> is an <c>AiNames.McpConnectionStates</c> value. Never carries a
/// token, a secret or an argument.
/// </summary>
public sealed record McpConnectionResponse(
    Guid Id,
    string ClientName,
    Guid TenantId,
    string TenantName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<string> Scopes,
    string State,
    DateTimeOffset? RevokedAt);

/// <summary>
/// Where the member points an external AI client. <see cref="ServerUrl"/> is the public HTTPS address of the MCP server; <see cref="Enabled"/>
/// is false where the external MCP server is not offered.
/// </summary>
public sealed record McpServerInfoResponse(string ServerUrl, bool Enabled);

/// <summary>
/// Structured refusal returned as the result of an external MCP tool call. It names the missing right and who can grant it, and never
/// contains data of another tenant or user. <see cref="Code"/> is one of <see cref="McpRefusalCodes"/>. <see cref="Message"/> is the
/// text for the caller, in the server default culture.
/// </summary>
public sealed record McpToolRefusal(
    string Code,
    McpRefusalCapability Capability,
    string MissingAuthorization,
    [property: JsonConverter(typeof(McpWhoCanGrantJsonConverter))] McpWhoCanGrant WhoCanGrant,
    string Link,
    string Message,
    Guid? PendingActionId = null,
    string? ConfirmationUrl = null,
    int? RetryAfterSeconds = null);

/// <summary>The capability a refusal concerns, by its registry name, family and effect level.</summary>
public sealed record McpRefusalCapability(string Name, string Family, string EffectLevel);

/// <summary>Who the member must ask for the missing authorization.</summary>
public enum McpWhoCanGrant
{
    TenantOwner,
    TenantAdministrator,
    UserInClient,
}

/// <summary>
/// Wire values of <see cref="McpWhoCanGrant"/>. They are fixed by the public contract and do not follow the .NET member names.
/// </summary>
public static class McpWhoCanGrantWire
{
    public const string TenantOwner = "CompanyOwner";
    public const string TenantAdministrator = "RoleAdministrator";
    public const string UserInClient = "UserInClient";

    public static string ToWire(McpWhoCanGrant value) => value switch
    {
        McpWhoCanGrant.TenantOwner => TenantOwner,
        McpWhoCanGrant.TenantAdministrator => TenantAdministrator,
        McpWhoCanGrant.UserInClient => UserInClient,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown grant holder."),
    };

    public static bool TryParse(string wire, out McpWhoCanGrant value)
    {
        switch (wire)
        {
            case TenantOwner: value = McpWhoCanGrant.TenantOwner; return true;
            case TenantAdministrator: value = McpWhoCanGrant.TenantAdministrator; return true;
            case UserInClient: value = McpWhoCanGrant.UserInClient; return true;
            default: value = default; return false;
        }
    }
}

/// <summary>JSON converter that writes and reads <see cref="McpWhoCanGrant"/> through <see cref="McpWhoCanGrantWire"/>.</summary>
public sealed class McpWhoCanGrantJsonConverter : JsonConverter<McpWhoCanGrant>
{
    public override McpWhoCanGrant Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var wire = reader.GetString();
        if (wire is not null && McpWhoCanGrantWire.TryParse(wire, out var value))
        {
            return value;
        }

        throw new JsonException($"Unknown whoCanGrant value '{wire}'.");
    }

    public override void Write(Utf8JsonWriter writer, McpWhoCanGrant value, JsonSerializerOptions options) =>
        writer.WriteStringValue(McpWhoCanGrantWire.ToWire(value));
}

/// <summary>
/// Stable public refusal codes of the external MCP server. Wire values are the constants, not the enum names. Codes whose
/// values keep their historic spelling (AC-5.1).
/// </summary>
public static class McpRefusalCodes
{
    public const string PolicyDenied = "policy_denied";
    public const string MemberRightMissing = "member_right_missing";
    public const string AssistantSuspended = "assistant_suspended";
    public const string AssistantDisabled = "assistant_disabled";
    public const string ConfirmationRequired = "confirmation_required";
    public const string ConnectionRevoked = "connection_revoked";
    public const string TenantAccessLost = "company_access_lost";
    public const string TenantNotEstablished = "company_not_established";
    public const string RateLimited = "rate_limited";
    public const string ResultTooLarge = "result_too_large";
    public const string UnknownCapability = "unknown_capability";

    /// <summary>The arguments do not match the tool schema: the message names the fields to correct.</summary>
    public const string InvalidArguments = "invalid_arguments";

    /// <summary>The tool did not run for a reason that is not public. The internal reason is never sent.</summary>
    public const string ToolUnavailable = "tool_unavailable";
}
