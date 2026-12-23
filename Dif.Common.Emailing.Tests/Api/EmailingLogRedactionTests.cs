namespace Dif.Common.Emailing.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using Dif.Common.Emailing.Contracts;

/// <summary>Every operation of the operator API writes an audit line, and no line of the application carries a password, an address or content.</summary>
public class EmailingLogRedactionTests(EmailingApiEnabledFixture fixture) : IClassFixture<EmailingApiEnabledFixture>
{
    private const string _password = "Audit-Secret-Passw0rd-9";
    private const string _marker = "Marker-Body-Text-7731";
    private const string _victim = "victim@other.example.test";

    [Fact]
    public async Task EmailingOperations_WhenPerformed_ShouldLogOutcomesWithoutCredentialsAddressesOrContent()
    {
        // Arrange
        var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.SubjectHeader, "admin-1");
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.OperatorHeader, "true");
        var template = new UpdateEmailTemplateRequest(1, "Confirmation", $"Subject {_marker}", $"{{{{confirmation_url}}}} {_marker}", "<a href=\"{{confirmation_url}}\">x</a>", ["confirmation_url"]);
        var server = new UpdateEmailServerRequest("localhost", 2525, "None", "mailer", _password, false, "no-reply@example.test", "https://localhost:5103");

        // Act
        var updated = await client.PutAsJsonAsync("/emailing/templates/account-creation", template);
        var saved = await client.PutAsJsonAsync("/emailing/server", server);
        var refused = await client.PostAsJsonAsync("/emailing/server/test", new SendTestEmailRequest(_victim, null));

        // Assert
        var lines = fixture.Logs.Lines;
        Assert.Multiple(
            () => Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.BadRequest], new[] { updated, saved, refused }.Select(response => response.StatusCode)),
            () => Assert.Contains(lines, line => line.Contains("template account-creation updated to version 2 by admin-1", StringComparison.Ordinal)),
            () => Assert.Contains(lines, line => line.Contains("SMTP override saved by admin-1 (password replaced)", StringComparison.Ordinal)),
            () => Assert.Contains(lines, line => line.Contains("server.test by admin-1: recipient_not_allowed", StringComparison.Ordinal)),
            () => Assert.DoesNotContain(lines, line => line.Contains(_password, StringComparison.Ordinal)),
            () => Assert.DoesNotContain(lines, line => line.Contains(_marker, StringComparison.Ordinal)),
            () => Assert.DoesNotContain(lines, line => line.Contains(_victim, StringComparison.Ordinal)));
    }
}
