namespace Dif.Common.Auth.Front.Tests.Views;

using System.Net;
using Bunit;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Components.Views;
using FluentAssertions;

/// <summary>
/// <c>PasswordResetConfirmView</c>: two shared password fields,
/// a mismatch that never reaches the API, invalid links offering a new request, and no success state for uncertain failures.
/// </summary>
public class PasswordResetConfirmViewTests : AccountViewContext
{
    private const string _email = "owner@example.test";
    private const string _token = "tok-2";
    private const string _password = "New-Horse-43!";
    private const string _invalidLinkMessage = "Ce lien de réinitialisation est invalide, a expiré ou a déjà été utilisé.";
    private const string _uncertainMessage =
        "Nous n'avons pas pu confirmer la réinitialisation. Essayez de vous connecter avec votre nouveau mot de passe. Si la connexion échoue, demandez un nouveau lien.";

    [Fact]
    public void MissingEmailOrToken_ShowsInvalidLink_WithoutAForm()
    {
        // Act
        var cut = Render(_email, token: null);

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain(_invalidLinkMessage);
        cut.FindAll("form").Should().BeEmpty();
        cut.Find("a[href='/password-reset']").TextContent.Should().Be("Demander un nouveau lien");
    }

    [Fact]
    public void Render_WithAValidLink_IsASideEffectFreeGet_AndNeverCallsTheApi()
    {
        // Arrange + Act: opening the link (page load, scanner prefetch) changes nothing; only an explicit submit resets.
        var cut = Render();

        // Assert
        cut.FindAll("form").Should().HaveCount(1);
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Render_ShowsNewPasswordAndConfirmationFields_WithSharedToggles_AndNewPasswordAutocomplete()
    {
        // Act
        var cut = Render();

        // Assert
        cut.Find("label[for=password-reset-new-password]").TextContent.Should().Be("Nouveau mot de passe");
        cut.Find("label[for=password-reset-confirm-password]").TextContent.Should().Be("Confirmer le mot de passe");

        var newPassword = cut.Find("input#password-reset-new-password");
        var confirmation = cut.Find("input#password-reset-confirm-password");
        newPassword.GetAttribute("type").Should().Be("password");
        newPassword.GetAttribute("autocomplete").Should().Be("new-password");
        confirmation.GetAttribute("type").Should().Be("password");
        confirmation.GetAttribute("autocomplete").Should().Be("new-password");

        var toggles = cut.FindAll(".password-field button[data-password-toggle]");
        toggles.Should().HaveCount(2);
        toggles[0].GetAttribute("aria-controls").Should().Be("password-reset-new-password");
        toggles[1].GetAttribute("aria-controls").Should().Be("password-reset-confirm-password");
        toggles.Should().OnlyContain(button => button.GetAttribute("type") == "button" && button.GetAttribute("aria-pressed") == "false");
    }

    [Fact]
    public void Render_ShowsThePasswordRequirements_LinkedToBothFields()
    {
        // Act
        var cut = Render();

        // Assert
        var requirements = cut.Find("#password-reset-requirements");
        requirements.TextContent.Should().Contain("Au moins 6 caractères");
        cut.Find("input#password-reset-new-password").GetAttribute("aria-describedby").Should().Be("password-reset-requirements");
        cut.Find("input#password-reset-confirm-password").GetAttribute("aria-describedby").Should().Be("password-reset-requirements");
    }

    [Fact]
    public void Toggle_IsAPlainButton_ThatCannotSubmit_AndLeavesTheTypedValueAlone()
    {
        // Arrange
        var cut = Render();
        cut.Find("input#password-reset-new-password").Change(_password);

        // Act: the visibility toggle is handled by password-visibility.js (type switch only), so bUnit cannot click it.
        // The Blazor side guarantees it is a type="button" control, so it can never submit, and the bound value is untouched.
        var toggle = cut.Find(".password-field button[data-password-toggle][aria-controls=password-reset-new-password]");

        // Assert
        toggle.GetAttribute("type").Should().Be("button");
        cut.Instance.Form.NewPassword.Should().Be(_password);
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Submit_ValidPassword_CallsResetRoute_WithConfirmation_AndShowsSuccess()
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoContent());
        var cut = Render();

        // Act
        FillBoth(cut, _password, _password);
        cut.Find("form").Submit();

        // Assert
        Api.Verify(x => x.ResetPasswordAsync(
            It.Is<ResetPasswordRequest>(r => r.Email == _email && r.Token == _token && r.NewPassword == _password && r.ConfirmPassword == _password),
            It.IsAny<CancellationToken>()), Times.Once);
        cut.Find("[role=status]").TextContent.Should().Contain("Votre mot de passe a été réinitialisé.");
    }

    [Fact]
    public void Success_OffersASignInAction_FromConfiguredUrl_AndShowsNoForm()
    {
        // Arrange: no session is created by the page; the action only leads to sign-in.
        UseSignInUrl("https://auth.example.test/Account/Login");
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoContent());
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("a[href='https://auth.example.test/Account/Login']").TextContent.Should().Be("Se connecter");
        cut.FindAll("form").Should().BeEmpty();
    }

    [Fact]
    public void Submit_EmptyPassword_ShowsRequiredMessage_AtTheField_AndDoesNotCallTheApi()
    {
        // Arrange
        var cut = Render();

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-new-password-error").TextContent.Should().Be("Le nouveau mot de passe est obligatoire.");
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Submit_EmptyConfirmation_ShowsRequiredMessage_AtTheConfirmField_AndDoesNotCallTheApi()
    {
        // Arrange
        var cut = Render();
        cut.Find("input#password-reset-new-password").Change(_password);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-confirm-password-error").TextContent.Should().Be("La confirmation du mot de passe est obligatoire.");
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Submit_WhenConfirmationDiffers_ShowsMismatch_WithoutCallingTheApi_AndAllowsARetry()
    {
        // Arrange: the mismatch is caught before Identity, so the token is not consumed.
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoContent());
        var cut = Render();
        FillBoth(cut, _password, "New-Horse-44!");

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-confirm-password-error").TextContent.Should().Be("Les mots de passe ne correspondent pas.");
        cut.Find("input#password-reset-confirm-password").GetAttribute("aria-describedby").Should().Contain("password-reset-confirm-password-error");
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Never);

        // Retry with a matching confirmation.
        cut.Find("input#password-reset-confirm-password").Change(_password);
        cut.Find("form").Submit();
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Once);
        cut.Find("[role=status]").TextContent.Should().Contain("Votre mot de passe a été réinitialisé.");
    }

    [Fact]
    public void Submit_WhenServerRejectsThePolicy_ShowsTheMessageAtTheField_AndKeepsTheLinkUsable()
    {
        // Arrange: Identity reports policy failures under "Password"; the token guidance is not shown.
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FieldFailure("Password", "Le mot de passe doit contenir au moins 6 caractères."));
        var cut = Render();
        FillBoth(cut, "weak", "weak");

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-new-password-error").TextContent.Should().Be("Le mot de passe doit contenir au moins 6 caractères.");
        cut.FindAll("[role=alert] a[href='/password-reset']").Should().BeEmpty("token guidance is not shown for a password error");
        cut.FindAll("form").Should().HaveCount(1, "the form stays so the user can correct the password");
    }

    [Fact]
    public void Submit_WhenServerReportsConfirmationMismatch_ShowsItAtTheConfirmField()
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FieldFailure("ConfirmPassword", "Les mots de passe ne correspondent pas."));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-confirm-password-error").TextContent.Should().Be("Les mots de passe ne correspondent pas.");
    }

    [Fact]
    public void Submit_InvalidOrExpiredToken_ShowsNeutralMessage_WithRequestNewLinkAction()
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure(HttpStatusCode.BadRequest));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain(_invalidLinkMessage);
        cut.Find("[role=alert] a[href='/password-reset']").TextContent.Should().Be("Demander un nouveau lien");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Submit_TokenRejectedUnderTokenKey_IsTreatedAsTheSameInvalidLink()
    {
        // Arrange: a tampered, other-account or reused token is indistinguishable from an expired one.
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FieldFailure("Token", _invalidLinkMessage));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain(_invalidLinkMessage);
        cut.Find("[role=alert] a[href='/password-reset']").TextContent.Should().Be("Demander un nouveau lien");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public void Submit_WhenBackendFails_DoesNotShowSuccess_AndGuidesToSignInOrANewLink(HttpStatusCode status)
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure(status));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        AssertUncertainState(cut);
    }

    [Fact]
    public void Submit_WhenNetworkFails_DoesNotShowSuccess_AndGuidesToSignInOrANewLink()
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection reset"));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        AssertUncertainState(cut);
    }

    [Fact]
    public void Submit_WhenRequestTimesOut_DoesNotShowSuccess_AndGuidesToSignInOrANewLink()
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("timeout"));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        AssertUncertainState(cut);
    }

    [Fact]
    public void Submit_WhenThrottled_ShowsTheRetryMessage_WithoutSuccessOrNewLinkAction()
    {
        // Arrange
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure(HttpStatusCode.TooManyRequests));
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("Trop de tentatives. Réessayez dans quelques minutes.");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Submit_WhileResetIsInFlight_DisablesSubmit_AndIgnoresRepeatSubmit()
    {
        // Arrange
        var release = new TaskCompletionSource<AuthResult>();
        Api.Setup(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()))
            .Returns(release.Task);
        var cut = Render();
        FillBoth(cut, _password, _password);

        // Act
        cut.Find("form").Submit();
        cut.Find("form").Submit();

        // Assert
        cut.Find("button[type=submit]").HasAttribute("disabled").Should().BeTrue();
        Api.Verify(x => x.ResetPasswordAsync(It.IsAny<ResetPasswordRequest>(), It.IsAny<CancellationToken>()), Times.Once);

        release.SetResult(NoContent());
        cut.WaitForAssertion(() => cut.Find("[role=status]"));
    }

    private static void AssertUncertainState(IRenderedComponent<PasswordResetConfirmView> cut)
    {
        cut.Find("[role=alert]").TextContent.Should().Contain(_uncertainMessage);
        cut.FindAll("[role=status]").Should().BeEmpty("an uncertain outcome is never reported as success");
        cut.Find("[role=alert] a[href='/Account/Login']").TextContent.Should().Be("Se connecter");
        cut.Find("[role=alert] a[href='/password-reset']").TextContent.Should().Be("Demander un nouveau lien");
    }

    private static void FillBoth(IRenderedComponent<PasswordResetConfirmView> cut, string password, string confirmation)
    {
        cut.Find("input#password-reset-new-password").Change(password);
        cut.Find("input#password-reset-confirm-password").Change(confirmation);
    }

    private IRenderedComponent<PasswordResetConfirmView> Render(string? email = _email, string? token = _token) =>
        RenderComponent<PasswordResetConfirmView>(parameters => parameters.Add(view => view.Email, email).Add(view => view.Token, token));
}
