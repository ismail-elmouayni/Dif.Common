namespace Dif.Common.AiHarness.Contracts;

/// <summary>A page of results. Same JSON members as the paged responses of the hosts (items, totalCount, page, pageSize).</summary>
public sealed record AiPagedResponse<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
