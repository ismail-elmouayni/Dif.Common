namespace Dif.Common.Emailing.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Tests.Support;

/// <summary>
/// The test-only <c>/emailing</c> API as an operator. Responses are checked for the absence of secrets; the test
/// send is checked against the capturing sender, never against a real mailbox.
/// </summary>
public class EmailingApiTests(EmailingApiEnabledFixture fixture) : IClassFixture<EmailingApiEnabledFixture>
{
    private const string _operator = "operator@example.test";
    private const string _secret = "Sup3r-Secret-Value-7";

    [Fact]
    public async Task ListTemplates_WhenPlatformAdmin_ShouldReturnTheThreeTemplatesWithoutCaching()
    {
        // Arrange
        var client = fixture.CreateClient();

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Get, "/emailing/templates"));
        var templates = await response.Content.ReadFromJsonAsync<List<EmailTemplateResponse>>();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(EmailTemplateIds.All, templates!.Select(template => template.Id).ToList()),
            () => Assert.Equal("no-store", response.Headers.CacheControl?.ToString()));
    }

    [Fact]
    public async Task ListTemplates_WhenAnonymous_ShouldReturnUnauthorized()
    {
        // Arrange
        var client = fixture.CreateClient();

        // Act
        var response = await client.GetAsync("/emailing/templates");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ListTemplates_WhenAuthenticatedWithoutPlatformAdmin_ShouldReturnForbidden()
    {
        // Arrange
        var client = fixture.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/emailing/templates");
        request.Headers.Add(TestAuthenticationHandler.SubjectHeader, "member-1");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateTemplate_WhenVersionIsStale_ShouldReturnConflictAndKeepTheTemplate()
    {
        // Arrange
        var client = fixture.CreateClient();
        var before = await (await client.SendAsync(Admin(HttpMethod.Get, "/emailing/templates/account-creation"))).Content.ReadFromJsonAsync<EmailTemplateResponse>();

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Put, "/emailing/templates/account-creation", UpdateBody(version: 99)));
        var current = await client.SendAsync(Admin(HttpMethod.Get, "/emailing/templates/account-creation"));
        var template = await current.Content.ReadFromJsonAsync<EmailTemplateResponse>();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode),
            () => Assert.Equal(before!.Version, template!.Version));
    }

    [Fact]
    public async Task UpdateTemplate_WhenNoVersionIsSent_ShouldReturnPreconditionRequired()
    {
        // Arrange
        var client = fixture.CreateClient();

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Put, "/emailing/templates/account-creation", UpdateBody(version: null)));

        // Assert
        Assert.Equal(HttpStatusCode.PreconditionRequired, response.StatusCode);
    }

    [Fact]
    public async Task UpdateTemplate_WhenVersionIsCurrentViaIfMatch_ShouldPersistAndReturnNextVersion()
    {
        // Arrange
        var client = fixture.CreateClient();
        var request = Admin(HttpMethod.Put, "/emailing/templates/account-creation", UpdateBody(version: null));
        request.Headers.TryAddWithoutValidation("If-Match", "\"1\"");

        // Act
        var response = await client.SendAsync(request);
        var saved = await response.Content.ReadFromJsonAsync<EmailTemplateResponse>();
        var read = await client.SendAsync(Admin(HttpMethod.Get, "/emailing/templates/account-creation"));
        var reloaded = await read.Content.ReadFromJsonAsync<EmailTemplateResponse>();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(2, saved!.Version),
            () => Assert.Equal("Nouveau sujet", reloaded!.Subject));
    }

    [Fact]
    public async Task UpdateTemplate_WhenContentCarriesACredentialMarker_ShouldReturnBadRequestAndKeepTheStoredTemplate()
    {
        // Arrange: the version is read first so the refusal comes from the content rule, not from the version check.
        var client = fixture.CreateClient();
        var before = await (await client.SendAsync(Admin(HttpMethod.Get, "/emailing/templates/password-changed"))).Content.ReadFromJsonAsync<EmailTemplateResponse>();
        var body = new UpdateEmailTemplateRequest(
            before!.Version,
            "Changement",
            "Mot de passe modifie password=x",
            "Modifie le {{changed_at}}.",
            "<p>Modifie le {{changed_at}}.</p>",
            ["changed_at"]);

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Put, "/emailing/templates/password-changed", body));
        var responseBody = await response.Content.ReadAsStringAsync();
        var current = await (await client.SendAsync(Admin(HttpMethod.Get, "/emailing/templates/password-changed"))).Content.ReadFromJsonAsync<EmailTemplateResponse>();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
            () => Assert.DoesNotContain("password=x", responseBody, StringComparison.OrdinalIgnoreCase),
            () => Assert.Equal(before!.Version, current!.Version),
            () => Assert.DoesNotContain("password=", current!.Subject, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Preview_WhenContextIsComplete_ShouldRenderWithoutSending()
    {
        // Arrange
        var client = fixture.CreateClient();
        var sentBefore = fixture.Emails.Sent.Count;
        var body = new PreviewEmailTemplateRequest(new Dictionary<string, string>
        {
            ["recovery_url"] = "https://app.example.test/password-reset/confirm?email=a&token=b",
            ["validity_duration"] = "60 minutes",
        });

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Post, "/emailing/templates/password-reset/preview", body));
        var rendered = await response.Content.ReadFromJsonAsync<RenderedEmailResponse>();
        await Task.Delay(100);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Contains("pendant 60 minutes", rendered!.TextBody, StringComparison.Ordinal),
            () => Assert.Equal(sentBefore, fixture.Emails.Sent.Count));
    }

    [Fact]
    public async Task Server_WhenPasswordIsStored_ShouldReportHasPasswordAndNeverEchoIt()
    {
        // Arrange
        var client = fixture.CreateClient();
        var update = new UpdateEmailServerRequest("localhost", 2525, "None", "mailer", _secret, false, "no-reply@example.test", "https://localhost:5103");

        // Act
        var put = await client.SendAsync(Admin(HttpMethod.Put, "/emailing/server", update));
        var putBody = await put.Content.ReadAsStringAsync();
        var get = await client.SendAsync(Admin(HttpMethod.Get, "/emailing/server"));
        var getBody = await get.Content.ReadAsStringAsync();
        var server = await client.SendAsync(Admin(HttpMethod.Delete, "/emailing/server/override"));
        var afterDelete = await client.SendAsync(Admin(HttpMethod.Get, "/emailing/server"));
        var baseline = await afterDelete.Content.ReadFromJsonAsync<EmailServerResponse>();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, put.StatusCode),
            () => Assert.DoesNotContain(_secret, putBody, StringComparison.Ordinal),
            () => Assert.DoesNotContain(_secret, getBody, StringComparison.Ordinal),
            () => Assert.Contains("\"hasPassword\":true", getBody, StringComparison.Ordinal),
            () => Assert.Contains("\"source\":\"override\"", getBody, StringComparison.Ordinal),
            () => Assert.Equal(HttpStatusCode.NoContent, server.StatusCode),
            () => Assert.Equal("baseline", baseline!.Source),
            () => Assert.False(baseline!.HasPassword));
    }

    [Fact]
    public async Task ServerTest_WhenRecipientIsTheOperator_ShouldSubmitOneSyntheticMessageWithCorrelationHeader()
    {
        // Arrange
        var client = fixture.CreateClient();
        var sentBefore = fixture.Emails.Sent.Count;

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Post, "/emailing/server/test", new SendTestEmailRequest(_operator, null)));
        var result = await response.Content.ReadFromJsonAsync<SendTestEmailResponse>();
        var correlation = response.Headers.GetValues("X-Correlation-Id").Single();
        var sent = fixture.Emails.Sent.Skip(sentBefore).ToList();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(result!.CorrelationId, correlation),
            () => Assert.Single(sent),
            () => Assert.Equal(correlation, sent[0].CorrelationId),
            () => Assert.StartsWith("https://example.invalid/", sent[0].Context.Values["recovery_url"], StringComparison.Ordinal),
            () => Assert.Contains("does not confirm delivery", result!.Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerTest_WhenRecipientIsNotApproved_ShouldFailAndSendNothing()
    {
        // Arrange
        var client = fixture.CreateClient();
        var sentBefore = fixture.Emails.Sent.Count;

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Post, "/emailing/server/test", new SendTestEmailRequest("victim@other.example.test", null)));
        await Task.Delay(50);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
            () => Assert.Equal(sentBefore, fixture.Emails.Sent.Count));
    }

    [Fact]
    public async Task ServerCheck_WhenNothingListensOnTheConfiguredPort_ShouldReportConnectionFailed()
    {
        // Arrange
        var client = fixture.CreateClient();

        // Act
        var response = await client.SendAsync(Admin(HttpMethod.Post, "/emailing/server/check"));
        var check = await response.Content.ReadFromJsonAsync<EmailServerCheckResponse>();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.False(check!.Succeeded),
            () => Assert.Equal("connection_failed", check!.Steps[0].Code));
    }

    private static HttpRequestMessage Admin(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add(TestAuthenticationHandler.SubjectHeader, "admin-1");
        request.Headers.Add(TestAuthenticationHandler.EmailHeader, _operator);
        request.Headers.Add(TestAuthenticationHandler.OperatorHeader, "true");
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }

    private static UpdateEmailTemplateRequest UpdateBody(int? version) =>
        new(version, "Confirmation", "Nouveau sujet", "Confirmez : {{confirmation_url}}", "<a href=\"{{confirmation_url}}\">Confirmer</a>", ["confirmation_url"]);
}
