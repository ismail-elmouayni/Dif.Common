using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// The list envelope of every list tool: <c>items</c>, <c>total</c>, <c>returned</c>, <c>page</c>, <c>pageSize</c>, <c>truncated</c> (more rows exist
/// beyond this page) and <c>nextCursor</c> (the page to ask next, as text; null on the last page). A first page is therefore never presented as the
/// whole set.
/// </summary>
public static class AiResultShaping
{
    public static JsonObject ForPaged<T>(AiPagedResponse<T> page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var truncated = (long)page.Page * page.PageSize < page.TotalCount;
        return new JsonObject
        {
            ["items"] = JsonSerializer.SerializeToNode(page.Items, AiJson.Options),
            ["total"] = page.TotalCount,
            ["returned"] = page.Items.Count,
            ["page"] = page.Page,
            ["pageSize"] = page.PageSize,
            ["truncated"] = truncated,
            ["nextCursor"] = truncated ? (page.Page + 1).ToString(CultureInfo.InvariantCulture) : null,
        };
    }

    /// <summary>A list that is not paged: the whole set is returned, so nothing is truncated.</summary>
    public static JsonObject ForList<T>(IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new JsonObject
        {
            ["items"] = JsonSerializer.SerializeToNode(items, AiJson.Options),
            ["total"] = items.Count,
            ["returned"] = items.Count,
            ["page"] = 1,
            ["pageSize"] = items.Count,
            ["truncated"] = false,
            ["nextCursor"] = null,
        };
    }
}
