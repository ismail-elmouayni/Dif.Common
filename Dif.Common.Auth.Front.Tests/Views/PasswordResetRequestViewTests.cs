namespace Dif.Common.Auth.Front.Tests.Views;

using System.Net;
using Bunit;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Components.Views;
using FluentAssertions;

/// <summary>
/// <c>PasswordResetRequestView</c>: the same neutral acknowledgement for
/// every address, a loading state with a double-submit guard, and French copy for validation, throttling and an unreachable API.
/// </summary>
public class PasswordResetRequestViewTests : AccountViewContext
{
    private const string _neutralAcknowledgement =
        "Si cette adresse correspond à un compte éligible, vous recevrez un e-mail contenant les instructions de réinitialisation.";

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("owner@")]
    [InlineData("not-an-email")]
    public void Submit_WithEmptyOrInvalidEmail_ShowsFrenchMessage_AndDoesNotCallTheApi(string email)
    {
        // Arrange
        var cut = RenderComponent<PasswordResetRequestView>();
        cut.Find("input#password-reset-email").Change(email);

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-email-error").TextContent.Should().NotBeNullOrWhiteSpace();
        Api.Verify(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Submit_WithoutEmail_ShowsRequiredMessage_AndDoesNotCallTheApi()
    {
        // Arrange
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find("#password-reset-email-error").TextContent.Should().Be("L'adresse e-mail est obligatoire.");
        cut.Find("input#password-reset-email").GetAttribute("aria-invalid").Should().Be("true");
        Api.Verify(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Render_LabelsTheEmailField_WithEmailAutocomplete()
    {
        // Act
        var cut = RenderComponent<PasswordResetRequestView>();

        // Assert (programmatic labels)
        cut.Find("label[for=password-reset-email]").TextContent.Should().Be("Adresse e-mail");
        var input = cut.Find("input#password-reset-email");
        input.GetAttribute("type").Should().Be("email");
        input.GetAttribute("autocomplete").Should().Be("email");
    }

    [Fact]
    public void Submit_ValidEmail_CallsRequestRoute_AndShowsNeutralAcknowledgement()
    {
        // Arrange
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Ok(new RequestPasswordResetResponse("ok")));
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("input#password-reset-email").Change("owner@example.test");
        cut.Find("form").Submit();

        // Assert
        Api.Verify(x => x.RequestPasswordResetAsync(
            It.Is<RequestPasswordResetRequest>(r => r.Email == "owner@example.test"),
            It.IsAny<CancellationToken>()), Times.Once);
        cut.Find("[role=status]").TextContent.Should().Contain(_neutralAcknowledgement);
    }

    [Fact]
    public void Acknowledgement_AddsDelayHint_AndInvitesRetry_WithoutClaimingDelivery()
    {
        // Arrange
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Ok(new RequestPasswordResetResponse("ok")));
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("input#password-reset-email").Change("owner@example.test");
        cut.Find("form").Submit();

        // Assert
        var status = cut.Find("[role=status]").TextContent;
        status.Should().Contain("quelques minutes");
        status.Should().Contain("courriers indésirables");
        status.Should().Contain("réessayez plus tard");
        status.Should().NotContain("vient de lui être envoyé");
    }

    [Fact]
    public void Submit_UnknownAddress_ShowsTheSameMessage_AsAKnownAddress()
    {
        // Arrange: the API answers both addresses identically.
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Ok(new RequestPasswordResetResponse("ok")));
        var known = RenderComponent<PasswordResetRequestView>();
        var unknown = RenderComponent<PasswordResetRequestView>();

        // Act
        known.Find("input#password-reset-email").Change("owner@example.test");
        known.Find("form").Submit();
        unknown.Find("input#password-reset-email").Change("nobody@example.test");
        unknown.Find("form").Submit();

        // Assert
        unknown.Find("[role=status]").TextContent.Should().Be(known.Find("[role=status]").TextContent);
    }

    [Fact]
    public void Submit_WhileRequestIsInFlight_DisablesSubmit_ShowsLoadingText_AndIgnoresRepeatSubmit()
    {
        // Arrange: the API call stays pending until the test releases it.
        var release = new TaskCompletionSource<AuthResult<RequestPasswordResetResponse>>();
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .Returns(release.Task);
        var cut = RenderComponent<PasswordResetRequestView>();
        cut.Find("input#password-reset-email").Change("owner@example.test");

        // Act
        cut.Find("form").Submit();
        cut.Find("form").Submit();

        // Assert
        var button = cut.Find("button[type=submit]");
        button.HasAttribute("disabled").Should().BeTrue();
        button.TextContent.Should().Be("Envoi en cours…");
        cut.Find("form").GetAttribute("aria-busy").Should().Be("true");
        Api.Verify(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()), Times.Once);

        release.SetResult(Ok(new RequestPasswordResetResponse("ok")));
        cut.WaitForAssertion(() => cut.Find("[role=status]").TextContent.Should().Contain(_neutralAcknowledgement));
    }

    [Fact]
    public void Submit_WhenThrottled_ShowsGenericRetryMessage_WithoutSuccessScreen_AndReEnablesSubmit()
    {
        // Arrange
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure<RequestPasswordResetResponse>(HttpStatusCode.TooManyRequests));
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("input#password-reset-email").Change("owner@example.test");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("Trop de tentatives. Réessayez dans quelques minutes.");
        cut.FindAll("[role=status]").Should().BeEmpty();
        cut.Find("button[type=submit]").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Submit_WhenServerFails_ShowsRetryMessage_AndNeverAcknowledges()
    {
        // Arrange
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure<RequestPasswordResetResponse>(HttpStatusCode.InternalServerError));
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("input#password-reset-email").Change("owner@example.test");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("La demande n'a pas pu être envoyée. Réessayez plus tard.");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Submit_WhenApiIsUnreachable_ShowsUnreachableMessage_AndNeverAcknowledges()
    {
        // Arrange
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("input#password-reset-email").Change("owner@example.test");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("L'API est injoignable. Réessayez dans quelques instants.");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Submit_WhenRequestTimesOut_ShowsUnreachableMessage_AndNeverAcknowledges()
    {
        // Arrange
        Api.Setup(x => x.RequestPasswordResetAsync(It.IsAny<RequestPasswordResetRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("timeout"));
        var cut = RenderComponent<PasswordResetRequestView>();

        // Act
        cut.Find("input#password-reset-email").Change("owner@example.test");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("L'API est injoignable. Réessayez dans quelques instants.");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Render_BackLinkToSignIn_IsBuiltFromConfiguredUrl()
    {
        // Arrange: the configured address wins over any hard-coded path.
        UseSignInUrl("https://auth.example.test/Account/Login");

        // Act
        var cut = RenderComponent<PasswordResetRequestView>();

        // Assert
        cut.Find("a[href='https://auth.example.test/Account/Login']").TextContent.Should().Be("Retour à la connexion");
    }

    [Fact]
    public void Render_BackLinkToSignIn_DefaultsToTheWebChallengeEndpoint()
    {
        // Act
        var cut = RenderComponent<PasswordResetRequestView>();

        // Assert
        cut.Find("a[href='/Account/Login']").TextContent.Should().Be("Retour à la connexion");
    }
}
