using Dif.Common.AiHarness.Client.ViewModels;
using Microsoft.AspNetCore.Components;

namespace Dif.Common.AiHarness.Web;

/// <summary>
/// Settings of the screens: the ViewModel settings (local provider identifier, timings) and the optional templates of the page header and of
/// the card. Without a template the package draws its own header and card (<c>aih-</c> classes over the <c>--aih-*</c> tokens); a host that has
/// its own <c>PageHeader</c> and <c>Card</c> passes them here and keeps its exact look.
/// </summary>
public sealed class AiHarnessWebOptions
{
    /// <summary>The settings the ViewModels get: the local provider identifier of the host, the poll intervals.</summary>
    public AiViewModelOptions ViewModel { get; } = new();

    /// <summary>
    /// The name of the product the screens name (the MCP steps and the consent texts). The texts keep it as a placeholder, so the package names no
    /// product: a host sets its own name here.
    /// </summary>
    public string ProductName { get; set; } = "Assistant IA";

    /// <summary>Optional page header template. Receives the title, the subtitle and the actions of the page.</summary>
    public RenderFragment<AiPageHeaderModel>? PageHeader { get; set; }

    /// <summary>Optional card template. Receives the title and the content of the card.</summary>
    public RenderFragment<AiCardModel>? Card { get; set; }
}

/// <summary>The values a page header template receives.</summary>
/// <param name="Title">The page title.</param>
/// <param name="Subtitle">The introduction line under the title, or null.</param>
/// <param name="Actions">The page actions (the single primary action on the right), or null.</param>
public sealed record AiPageHeaderModel(string Title, string? Subtitle, RenderFragment? Actions);

/// <summary>The values a card template receives.</summary>
/// <param name="Title">The card title.</param>
/// <param name="Content">The card content.</param>
public sealed record AiCardModel(string Title, RenderFragment Content);
