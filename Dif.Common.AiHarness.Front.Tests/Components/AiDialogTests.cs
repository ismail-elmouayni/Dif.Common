using Bunit;
using Dif.Common.AiHarness.Web.Components.Ui;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiDialogTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiDialog_ShouldBeAModalNamedByItsTitle()
    {
        var dialog = _fixture.RenderComponent<AiDialog>(parameters => parameters
            .Add(p => p.Title, "Confirmer")
            .Add(p => p.ChildContent, builder => builder.AddMarkupContent(0, "<p>Corps</p>")));

        var element = dialog.Find("[role='dialog']");
        Assert.Multiple(
            () => Assert.Equal("true", element.GetAttribute("aria-modal")),
            () => Assert.Equal(dialog.Find("h2").Id, element.GetAttribute("aria-labelledby")),
            () => Assert.Equal("Confirmer", dialog.Find("h2").TextContent));
    }

    [Fact]
    public void AiDialog_WhenEscapeIsPressed_ShouldRaiseTheCloseCallback()
    {
        var closed = 0;
        var dialog = _fixture.RenderComponent<AiDialog>(parameters => parameters
            .Add(p => p.Title, "Confirmer")
            .Add(p => p.OnClose, () => closed++));

        dialog.Find(".aih-dialog-layer").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

        Assert.Equal(1, closed);
    }

    [Fact]
    public void AiDialog_WhenCloseButtonIsClicked_ShouldRaiseTheCloseCallback()
    {
        var closed = 0;
        var dialog = _fixture.RenderComponent<AiDialog>(parameters => parameters
            .Add(p => p.Title, "Confirmer")
            .Add(p => p.OnClose, () => closed++));

        dialog.Find("[data-testid='aih-dialog-close']").Click();

        Assert.Equal(1, closed);
    }

    [Fact]
    public void AiConfirmDialog_ShouldFocusTheCancelButtonFirstAndMarkTheConfirmAsDanger()
    {
        var dialog = _fixture.RenderComponent<AiConfirmDialog>(parameters => parameters
            .Add(p => p.Title, "Supprimer ?")
            .Add(p => p.Message, "Action définitive.")
            .Add(p => p.ConfirmLabel, "Supprimer")
            .Add(p => p.CancelLabel, "Annuler")
            .Add(p => p.Danger, true));

        var cancel = dialog.Find("button[data-autofocus]");
        var confirm = dialog.Find("button.aih-button--danger");
        Assert.Multiple(
            () => Assert.Equal("Annuler", cancel.TextContent),
            () => Assert.Equal("Supprimer", confirm.TextContent),
            () => Assert.Contains("Action définitive.", dialog.Markup),
            () => Assert.Equal(2, dialog.FindAll("button").Count));
    }

    [Fact]
    public void AiConfirmDialog_WhenTheActionRuns_ShouldIgnoreTheButtonsAndKeepThemFocusable()
    {
        var calls = 0;
        var dialog = _fixture.RenderComponent<AiConfirmDialog>(parameters => parameters
            .Add(p => p.Title, "Supprimer ?")
            .Add(p => p.Message, "Action définitive.")
            .Add(p => p.ConfirmLabel, "Supprimer")
            .Add(p => p.CancelLabel, "Annuler")
            .Add(p => p.Busy, true)
            .Add(p => p.OnConfirm, () => calls++)
            .Add(p => p.OnCancel, () => calls++));

        foreach (var button in dialog.FindAll("button"))
        {
            button.Click();
        }

        Assert.Multiple(
            () => Assert.Equal(0, calls),
            () => Assert.All(dialog.FindAll("button"), button => Assert.Equal("true", button.GetAttribute("aria-disabled"))),
            () => Assert.All(dialog.FindAll("button"), button => Assert.False(button.HasAttribute("disabled"))));
    }
}
