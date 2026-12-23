namespace Dif.Common.Auth.Front.Tests.Views;

using System.Net;
using Bunit;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Components.Views;
using FluentAssertions;

/// <summary>
/// <c>RegistrationView</c>: validation before any call, one generic
/// success message whether or not the address is already registered, and the failure copy for throttling, field errors
/// and an unreachable API.
/// </summary>
public class RegistrationViewTests : AccountViewContext
{
    private const string _genericSuccess = "Si cette adresse peut être utilisée, un e-mail de confirmation vient de lui être envoyé.";

    [Fact]
    public void RegistrationView_ShouldOfferAnAccessibleNonSubmittingPasswordToggle()
    {
        var cut = RenderComponent<RegistrationView>();
        var input = cut.Find("#register-password");
        var button = cut.Find(".password-field button[data-password-toggle]");

        Assert.Multiple(
            () => Assert.Equal("password", input.GetAttribute("type")),
            () => Assert.Equal("new-password", input.GetAttribute("autocomplete")),
            () => Assert.Equal("button", button.GetAttribute("type")),
            () => Assert.Equal(input.Id, button.GetAttribute("aria-controls")),
            () => Assert.Equal("false", button.GetAttribute("aria-pressed")),
            () => Assert.Equal("Afficher le mot de passe", button.GetAttribute("aria-label")));
    }

    [Fact]
    public void RegistrationView_RendersLabelledFields_AndCallsNothingOnRender()
    {
        // Act
        var cut = RenderComponent<RegistrationView>();

        // Assert
        cut.Find("label[for=register-email]").TextContent.Should().Be("Adresse e-mail");
        cut.Find("label[for=register-password]").TextContent.Should().Be("Mot de passe");
        cut.Find("input#register-email").GetAttribute("type").Should().Be("email");
        cut.Find("input#register-password").GetAttribute("type").Should().Be("password");
        Api.Verify(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Submit_WithoutEmail_ShowsFrenchValidation_AndDoesNotCallTheApi()
    {
        // Arrange
        var cut = RenderComponent<RegistrationView>();

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.Find(".validation-message").TextContent.Should().Contain("L'adresse e-mail est obligatoire.");
        Api.Verify(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Submit_ValidForm_CallsRegisterUserCommandRoute_AndShowsGenericConfirmation()
    {
        // Arrange
        Api.Setup(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Ok(new RegisterUserResponse("ok")));
        var cut = RenderComponent<RegistrationView>();

        // Act
        Fill(cut, "owner@example.test", "Correct-Horse-42!");
        cut.Find("form").Submit();

        // Assert
        Api.Verify(x => x.RegisterAsync(
            It.Is<RegisterUserRequest>(r => r.Email == "owner@example.test" && r.Password == "Correct-Horse-42!"),
            It.IsAny<CancellationToken>()), Times.Once);
        cut.Find("[role=status]").TextContent.Should().Contain(_genericSuccess);
        cut.FindAll("form").Should().BeEmpty("the form is replaced by the confirmation");
    }

    [Fact]
    public void Submit_AlreadyRegisteredAddress_ShowsTheSameGenericConfirmation_AsANewAddress()
    {
        // Arrange: the API answers an existing address exactly like a new one (no account enumeration).
        Api.Setup(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Ok(new RegisterUserResponse("ok")));
        var fresh = RenderComponent<RegistrationView>();
        var existing = RenderComponent<RegistrationView>();

        // Act
        Fill(fresh, "new@example.test", "Correct-Horse-42!");
        fresh.Find("form").Submit();
        Fill(existing, "owner@example.test", "Correct-Horse-42!");
        existing.Find("form").Submit();

        // Assert
        existing.Find("[role=status]").TextContent.Should().Be(fresh.Find("[role=status]").TextContent);
        existing.Find("[role=status]").TextContent.Should().Contain(_genericSuccess);
    }

    [Fact]
    public void Submit_ServerFieldError_ShowsTheMessage_InAnAlert()
    {
        // Arrange
        Api.Setup(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FieldFailure<RegisterUserResponse>("Password", "Mot de passe trop faible."));
        var cut = RenderComponent<RegistrationView>();

        // Act
        Fill(cut, "owner@example.test", "weak");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain("Mot de passe trop faible.");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Submit_WhenThrottled_ShowsRetryMessage()
    {
        // Arrange
        Api.Setup(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure<RegisterUserResponse>(HttpStatusCode.TooManyRequests));
        var cut = RenderComponent<RegistrationView>();

        // Act
        Fill(cut, "owner@example.test", "Correct-Horse-42!");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("Trop de tentatives. Réessayez dans quelques minutes.");
    }

    [Fact]
    public void Submit_WhenApiUnreachable_ShowsUnavailableMessage_InsteadOfThrowing()
    {
        // Arrange
        Api.Setup(x => x.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));
        var cut = RenderComponent<RegistrationView>();

        // Act
        Fill(cut, "owner@example.test", "Correct-Horse-42!");
        cut.Find("form").Submit();

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("L'API est injoignable. Réessayez dans quelques instants.");
    }

    private static void Fill(IRenderedComponent<RegistrationView> cut, string email, string password)
    {
        cut.Find("input#register-email").Change(email);
        cut.Find("input#register-password").Change(password);
    }
}
