using System.Globalization;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax.Inlines;

namespace Dif.Common.AiHarness.Web.Rendering;

/// <summary>
/// Renders the prose of the model as Markdown. Raw HTML is disabled and model links stay inert: a link shows its text and its address as text,
/// an autolink is plain text, so nothing navigates and no remote image is requested.
/// </summary>
internal static class AiMarkdown
{
    private static readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseSoftlineBreakAsHardlineBreak()
        .Build();

    public static string Render(string content)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var renderer = new HtmlRenderer(writer);
        _pipeline.Setup(renderer);
        renderer.ObjectRenderers.Insert(0, new InertLinkRenderer());
        renderer.ObjectRenderers.Insert(0, new InertAutolinkRenderer());
        renderer.Render(Markdown.Parse(content, _pipeline));
        return writer.ToString();
    }

    private sealed class InertLinkRenderer : LinkInlineRenderer
    {
        protected override void Write(HtmlRenderer renderer, LinkInline link)
        {
            renderer.WriteChildren(link);
            if (link.Url is { Length: > 0 } url)
            {
                renderer.Write(" (");
                renderer.WriteEscape(url);
                renderer.Write(")");
            }
        }
    }

    private sealed class InertAutolinkRenderer : AutolinkInlineRenderer
    {
        protected override void Write(HtmlRenderer renderer, AutolinkInline link) =>
            renderer.WriteEscape(link.Url);
    }
}
