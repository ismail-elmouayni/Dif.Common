namespace Dif.Common.Auth.Front.Tests.Client;

using System.Net;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts;
using FluentAssertions;
using static Dif.Common.Auth.Front.Tests.Support.SessionDoubles;

/// <summary>
/// The account-lifecycle and sign-out methods on <see cref="AuthClient"/>:
/// each one calls the route of the server with the shared request, and surfaces the outcome as an
/// <see cref="AuthResult"/> rather than throwing.
/// </summary>
public class AuthClientTests
{
    [Fact]
    public async Task RegisterAsync_PostsRegisterUserRequest_AndReturnsTheGenericMessage()
    {
        // Arrange
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.OK, new { message = "Vérifiez votre boîte mail." }));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.RegisterAsync(new RegisterUserRequest("owner@example.test", "Correct-Horse-42!", "Owner"));

        // Assert
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Method.Should().Be(HttpMethod.Post);
        handler.Requests[0].Path.Should().Be("/auth/register");
        handler.Requests[0].Body.Should().Contain("\"email\":\"owner@example.test\"").And.Contain("\"password\":\"Correct-Horse-42!\"");
        result.IsSuccess.Should().BeTrue();
        result.Value!.Message.Should().Be("Vérifiez votre boîte mail.");
    }

    [Fact]
    public async Task RegisterAsync_MapsValidationErrors_ToFieldErrors()
    {
        // Arrange: the 400 body shape read by AuthClient (Errors: { field: [msg] }).
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.BadRequest, new
        {
            Errors = new Dictionary<string, string[]> { ["Password"] = ["Mot de passe trop court."] },
        }));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.RegisterAsync(new RegisterUserRequest("owner@example.test", "x", null));

        // Assert
        result.IsValidationFailure.Should().BeTrue();
        result.FieldErrors.Should().ContainKey("Password").WhoseValue.Should().Equal("Mot de passe trop court.");
    }

    [Fact]
    public async Task ConfirmEmailAsync_PostsConfirmEmailRequest_ToConfirmEmailRoute()
    {
        // Arrange
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.ConfirmEmailAsync(new ConfirmEmailRequest("user-1", "tok-1"));

        // Assert
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Path.Should().Be("/auth/confirm-email");
        handler.Requests[0].Body.Should().Contain("\"userId\":\"user-1\"").And.Contain("\"token\":\"tok-1\"");
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ConfirmEmailAsync_InvalidToken_ReturnsBadRequestWithoutThrowing()
    {
        // Arrange
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.BadRequest, new { message = "Lien invalide." }));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.ConfirmEmailAsync(new ConfirmEmailRequest("user-1", "expired"));

        // Assert
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task RequestPasswordResetAsync_PostsToRequestRoute()
    {
        // Arrange
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.OK, new { message = "Si un compte existe…" }));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.RequestPasswordResetAsync(new RequestPasswordResetRequest("owner@example.test"));

        // Assert
        handler.Requests[0].Path.Should().Be("/auth/password-reset/request");
        handler.Requests[0].Body.Should().Contain("\"email\":\"owner@example.test\"");
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ResetPasswordAsync_PostsToConfirmRoute_WithEmailTokenAndNewPassword()
    {
        // Arrange
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.ResetPasswordAsync(new ResetPasswordRequest("owner@example.test", "tok-2", "New-Horse-43!", "New-Horse-43!"));

        // Assert
        handler.Requests[0].Path.Should().Be("/auth/password-reset/confirm");
        handler.Requests[0].Body.Should().Contain("\"token\":\"tok-2\"").And.Contain("\"newPassword\":\"New-Horse-43!\"");
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task SignOutAsync_PostsToAuthSignOut_AndReturnsTheResult()
    {
        // Arrange
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new AuthClient(new HttpClient(handler) { BaseAddress = Api });

        // Act
        var result = await client.SignOutAsync();

        // Assert
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Method.Should().Be(HttpMethod.Post);
        handler.Requests[0].Path.Should().Be("/auth/sign-out");
        result.IsSuccess.Should().BeTrue();
    }

    private sealed record SentRequest(HttpMethod Method, string Path, string Body);

    /// <summary>Records each request's method, path and body, and answers with a canned response.</summary>
    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<SentRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new SentRequest(request.Method, request.RequestUri!.AbsolutePath, body));
            return respond(request);
        }
    }
}
