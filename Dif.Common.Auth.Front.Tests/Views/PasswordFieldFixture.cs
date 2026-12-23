namespace Dif.Common.Auth.Front.Tests.Views;

using Bunit;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Components;

/// <summary>Owns the bUnit context and renders <c>PasswordField</c> around a password input.</summary>
public sealed class PasswordFieldFixture : AccountViewContext
{
    public const string InputId = "password-input";

    /// <summary>Renders with the icons of a host that draws them from a sprite.</summary>
    public IRenderedComponent<PasswordField> Render()
    {
        Options.IconTemplate = name => builder =>
            builder.AddMarkupContent(0, $"""<svg class="icon" aria-hidden="true"><use href="icons/sprite.svg#icon-{name}" /></svg>""");
        return RenderWithPackageIcons();
    }

    public IRenderedComponent<PasswordField> RenderWithPackageIcons() =>
        RenderComponent<PasswordField>(parameters => parameters
            .Add(p => p.InputId, InputId)
            .AddChildContent($"<input id=\"{InputId}\" type=\"password\" />"));
}
