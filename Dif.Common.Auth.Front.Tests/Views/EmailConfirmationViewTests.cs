namespace Dif.Common.Auth.Front.Tests.Views;

using System.Net;
using Bunit;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Components.Views;
using FluentAssertions;

/// <summary>
/// <c>EmailConfirmationView</c>: the link's userId and token
/// go to <c>ConfirmEmailCommand</c>, and a used, expired or malformed link is reported as an invalid link, not an exception.
/// </summary>
public class EmailConfirmationViewTests : AccountViewContext
{
    private const string _userId = "user-1";
    private const string _token = "tok-1";

    [Fact]
    public void MissingLinkParameters_ShowsInvalidLink_AndCallsNothing()
    {
        // Act
        var cut = Render(null, null);

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain("Ce lien de confirmation est invalide ou a expiré.");
        Api.Verify(x => x.ConfirmEmailAsync(It.IsAny<ConfirmEmailRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ValidLink_CallsConfirmEmailWithUserIdAndToken_AndShowsConfirmed()
    {
        // Arrange
        Api.Setup(x => x.ConfirmEmailAsync(It.IsAny<ConfirmEmailRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoContent());

        // Act
        var cut = Render(_userId, _token);
        cut.WaitForState(() => cut.Markup.Contains("Votre adresse e-mail est confirmée"), TimeSpan.FromSeconds(5));

        // Assert
        Api.Verify(x => x.ConfirmEmailAsync(
            It.Is<ConfirmEmailRequest>(r => r.UserId == _userId && r.Token == _token),
            It.IsAny<CancellationToken>()), Times.Once);
        cut.Find("a.btn-primary").GetAttribute("href").Should().Be("/Account/Login");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    public void UsedOrExpiredToken_ShowsInvalidLink_WithANewRegistrationHint(HttpStatusCode status)
    {
        // Arrange
        Api.Setup(x => x.ConfirmEmailAsync(It.IsAny<ConfirmEmailRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure(status));

        // Act
        var cut = Render(_userId, _token);
        cut.WaitForState(() => cut.Markup.Contains("invalide ou a expiré"), TimeSpan.FromSeconds(5));

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain("Ce lien de confirmation est invalide ou a expiré.");
        cut.Find("a[href='/register']").TextContent.Should().Be("créer un compte");
    }

    [Fact]
    public void ServerError_ShowsGenericFailure_NotTheInvalidLinkMessage()
    {
        // Arrange
        Api.Setup(x => x.ConfirmEmailAsync(It.IsAny<ConfirmEmailRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure(HttpStatusCode.InternalServerError));

        // Act
        var cut = Render(_userId, _token);
        cut.WaitForState(() => cut.Markup.Contains("n'a pas pu être effectuée"), TimeSpan.FromSeconds(5));

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Be("La confirmation n'a pas pu être effectuée. Réessayez plus tard.");
    }

    [Fact]
    public void ApiUnreachable_ShowsGenericFailure_InsteadOfThrowing()
    {
        // Arrange
        Api.Setup(x => x.ConfirmEmailAsync(It.IsAny<ConfirmEmailRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));

        // Act
        var cut = Render(_userId, _token);
        cut.WaitForState(() => cut.Markup.Contains("n'a pas pu être effectuée"), TimeSpan.FromSeconds(5));

        // Assert
        cut.Find("[role=alert]").TextContent.Should().Contain("n'a pas pu être effectuée");
    }

    private IRenderedComponent<EmailConfirmationView> Render(string? userId, string? token) =>
        RenderComponent<EmailConfirmationView>(parameters => parameters.Add(view => view.UserId, userId).Add(view => view.Token, token));
}
