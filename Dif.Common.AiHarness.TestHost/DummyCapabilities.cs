using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Mcp.ListUnavailableCapabilities;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.TestHost;

/// <summary>
/// The dummy capabilities of the test host. <see cref="ListItems"/> is a read capability that echoes the tenant it ran for, so tests can prove the
/// tenant came from the context. <see cref="RenameItem"/> is a validation-level capability: the policy always asks the user to confirm it.
/// <see cref="ExportItems"/> returns a result larger than the MCP result limit. <see cref="ListUnavailable"/> is an information tool reachable only
/// from an MCP client, as in Compta.AI.
/// </summary>
public static class DummyCapabilities
{
    public static readonly AiCapabilityFamily Catalog = new("Catalog");

    public const string ListItemsName = "list_items";

    public const string RenameItemName = "rename_item";

    public const string ExportItemsName = "export_items";

    public const string ListUnavailableName = "list_unavailable_capabilities";

    public const string ListedLabel = "alpha";

    /// <summary>Characters in the oversized export: above the MCP result limit of 102400 bytes.</summary>
    public const int ExportSize = 150_000;

    #region snippet-capability
    public static AiCapability ListItems { get; } = new(
        ListItemsName,
        "Lists the items of the current tenant.",
        AiSchema.ForObject(AiSchemaField.Text("label", "Label")),
        Catalog,
        AiEffectLevel.Read,
        AiRequiredRight.Read,
        call => Task.FromResult(Result.Ok<object>(new { tenantId = call.TenantId, items = new[] { ListedLabel, "beta" } })));
    #endregion

    public static AiCapability RenameItem { get; } = new(
        RenameItemName,
        "Renames an item of the current tenant.",
        AiSchema.ForObject(AiSchemaField.Text("label", "New label", required: true)),
        Catalog,
        AiEffectLevel.Validate,
        AiRequiredRight.Write,
        call => Task.FromResult(Result.Ok<object>(new { renamed = true, tenantId = call.TenantId })),
        call => Task.FromResult(Result.Ok(new AiTargetSnapshot(null, [], [], []))),
        _ => Task.FromResult(new AiVerification(AiVerificationState.Succeeded, "The item was renamed.", [])));

    public static AiCapability ExportItems { get; } = new(
        ExportItemsName,
        "Exports every item of the current tenant as one document.",
        AiSchema.ForObject(),
        Catalog,
        AiEffectLevel.Read,
        AiRequiredRight.Read,
        _ => Task.FromResult(Result.Ok<object>(new { document = new string('x', ExportSize) })));

    public static AiCapability ListUnavailable { get; } = new(
        ListUnavailableName,
        "Lists the capabilities this client cannot use yet, with the reason and who can enable them.",
        AiSchema.ForObject(),
        Catalog,
        AiEffectLevel.Read,
        AiRequiredRight.Read,
        call => call.DispatchListAsync<ListUnavailableCapabilitiesQuery, McpToolRefusal>(new ListUnavailableCapabilitiesQuery(call.TenantId)),
        Exposure: AiToolExposure.ExternalMcpOnly);
}
