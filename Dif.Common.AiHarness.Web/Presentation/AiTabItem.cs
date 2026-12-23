namespace Dif.Common.AiHarness.Web.Presentation;

/// <summary>One tab of a page.</summary>
/// <param name="Id">The identifier of the tab, used in the ids of the tab and of its panel.</param>
/// <param name="Title">The visible title.</param>
/// <param name="Description">The line under the title; not shown on narrow screens.</param>
public sealed record AiTabItem(string Id, string Title, string Description);
