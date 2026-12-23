namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Tests.Support;

/// <summary>
/// The credential-marker rule applies to every content field and to create and update alike, so a stored template can never
/// carry a credential-like value that would break the catalog at the next start.
/// </summary>
public class EmailTemplateCredentialTests
{
    [Theory]
    [InlineData("subject")]
    [InlineData("text")]
    [InlineData("html")]
    [InlineData("name")]
    public void Create_WhenAnyFieldCarriesACredentialMarker_ShouldFailWithSecretDetected(string field)
    {
        // Arrange
        var name = field == "name" ? "Reset password=x" : "Reinitialisation";
        var subject = field == "subject" ? "Sujet password=x" : "Sujet";
        var text = field == "text" ? "Lien : {{recovery_url}} {{validity_duration}} PASSWORD=x" : "Lien : {{recovery_url}} {{validity_duration}}";
        var html = field == "html" ? "<a href=\"{{recovery_url}}\">x</a> {{validity_duration}} api_key=1" : "<a href=\"{{recovery_url}}\">x</a> {{validity_duration}}";

        // Act
        var result = EmailTemplate.Create(EmailTemplateIds.Definitions, EmailTemplateIds.PasswordReset, name, subject, text, html, EmailTemplateSamples.ResetKeys, 1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.SecretDetected, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void WithContent_WhenSubjectCarriesACredentialMarker_ShouldFailAndKeepThePreviousVersion()
    {
        // Arrange
        var template = EmailTemplateSamples.ResetTemplate();

        // Act
        var result = template.WithContent(
            "Reinitialisation",
            "Sujet secret=abc",
            "Lien : {{recovery_url}} ({{validity_duration}})",
            "<a href=\"{{recovery_url}}\">Reinitialiser</a> {{validity_duration}}",
            EmailTemplateSamples.ResetKeys);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.SecretDetected, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.Equal(1, template.Version),
            () => Assert.Equal("Reinitialisez votre mot de passe", template.Subject));
    }

    [Fact]
    public void Create_WhenContentHasNoCredentialMarker_ShouldSucceed()
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordChanged,
            "Changement",
            "Votre mot de passe a ete modifie",
            "Modifie le {{changed_at}}. Contactez-nous si ce n'etait pas vous.",
            "<p>Modifie le {{changed_at}}.</p>",
            EmailTemplateSamples.ChangedKeys,
            1);

        // Assert
        Assert.True(result.IsSuccess);
    }
}
