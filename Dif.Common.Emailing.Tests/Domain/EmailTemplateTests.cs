namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Tests.Support;

public class EmailTemplateTests
{
    [Fact]
    public void Create_WhenValidResetTemplate_ShouldReturnVersionOneWithDeclaredKeys()
    {
        // Arrange
        var template = EmailTemplateSamples.ResetTemplate();

        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "Reinitialisation",
            "Sujet",
            "Lien : {{recovery_url}} {{validity_duration}}",
            "<a href=\"{{recovery_url}}\">x</a> {{validity_duration}}",
            EmailTemplateSamples.ResetKeys,
            1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(EmailTemplateIds.PasswordReset, template.Id),
            () => Assert.Equal(1, template.Version),
            () => Assert.Equal(EmailTemplateSamples.ResetKeys, template.RequiredKeys));
    }

    [Fact]
    public void Create_WhenIdIsNotAKnownSlug_ShouldFailWithUnknownTemplateId()
    {
        // Act
        var result = EmailTemplate.Create(EmailTemplateIds.Definitions, "welcome", "x", "Sujet", "{{confirmation_url}}", "<a href=\"{{confirmation_url}}\">x</a>", EmailTemplateSamples.ConfirmationKeys, 1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.UnknownTemplateId, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenOlderAccountTemplateDoesNotDeclareOptionalLogoUrl_ShouldStillSucceed()
    {
        // Arrange
        var template = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.AccountCreation,
            "Confirmation",
            "Sujet",
            "{{confirmation_url}}",
            "<a href=\"{{confirmation_url}}\">Confirmer</a>",
            EmailTemplateIds.MandatoryKeys(EmailTemplateIds.AccountCreation),
            1).Value;
        var context = EmailTemplateSamples.Context(
            ("confirmation_url", "https://app.example.test/confirm-email?token=sample"),
            ("logo_url", "https://app.example.test/images/logo-mark.svg"));

        // Act
        var result = template.Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Contains("https://app.example.test/confirm-email", result.Value.HtmlBody, StringComparison.Ordinal),
            () => Assert.DoesNotContain("logo-mark.svg", result.Value.HtmlBody, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("{{ recovery_url")]
    [InlineData("{{}}")]
    [InlineData("{{recovery url}}")]
    [InlineData("{{recovery_url}} {{")]
    public void Create_WhenPlaceholderIsMalformed_ShouldFailWithPlaceholderMalformed(string malformed)
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "x",
            "Sujet",
            $"{malformed} {{{{recovery_url}}}} {{{{validity_duration}}}}",
            "<a href=\"{{recovery_url}}\">x</a> {{validity_duration}}",
            EmailTemplateSamples.ResetKeys,
            1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.PlaceholderMalformed, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenBodyUsesUndeclaredPlaceholder_ShouldFailWithKeyUndeclared()
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "x",
            "Sujet",
            "{{recovery_url}} {{validity_duration}} {{secret_value}}",
            "<a href=\"{{recovery_url}}\">x</a> {{validity_duration}}",
            EmailTemplateSamples.ResetKeys,
            1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.KeyUndeclared, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenDeclaredKeyIsNeverUsed_ShouldFailWithKeyUnused()
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "x",
            "Sujet",
            "{{recovery_url}}",
            "<a href=\"{{recovery_url}}\">x</a>",
            EmailTemplateSamples.ResetKeys,
            1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.KeyUnused, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenLinkPlaceholderMissingFromHtml_ShouldFailWithLinkPlaceholderMissing()
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "x",
            "Sujet",
            "{{recovery_url}} {{validity_duration}}",
            "<p>{{validity_duration}}</p>",
            EmailTemplateSamples.ResetKeys,
            1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.LinkPlaceholderMissing, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenPasswordResetDoesNotDeclareValidityDuration_ShouldFailWithMandatoryKeyMissing()
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordReset,
            "x",
            "Sujet",
            "{{recovery_url}}",
            "<a href=\"{{recovery_url}}\">x</a>",
            ["recovery_url"],
            1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.MandatoryKeyMissing, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenPasswordChangedDeclaresChangedAt_ShouldSucceedWithoutLinks()
    {
        // Act
        var result = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordChanged,
            "Mot de passe modifie",
            "Votre mot de passe a ete modifie",
            "Modifie le {{changed_at}}.",
            "<p>Modifie le {{changed_at}}.</p>",
            EmailTemplateSamples.ChangedKeys,
            1);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void WithContent_WhenValid_ShouldReturnNewInstanceWithNextVersionAndLeaveOriginalUnchanged()
    {
        // Arrange
        var original = EmailTemplateSamples.ResetTemplate();

        // Act
        var result = original.WithContent(
            "Nouveau nom",
            "Nouveau sujet",
            "Lien {{recovery_url}} pendant {{validity_duration}}",
            "<a href=\"{{recovery_url}}\">Ok</a> {{validity_duration}}",
            EmailTemplateSamples.ResetKeys);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.Version),
            () => Assert.Equal("Nouveau sujet", result.Value.Subject),
            () => Assert.Equal(1, original.Version),
            () => Assert.Equal("Reinitialisez votre mot de passe", original.Subject));
    }

    [Fact]
    public void WithContent_WhenRejected_ShouldNotChangeTemplate()
    {
        // Arrange
        var original = EmailTemplateSamples.ResetTemplate();

        // Act
        var result = original.WithContent("x", "Sujet", "pas de lien", "<p>pas de lien</p>", EmailTemplateSamples.ResetKeys);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(1, original.Version),
            () => Assert.Contains("{{recovery_url}}", original.TextBody));
    }

    [Fact]
    public void Render_WhenContextIsComplete_ShouldReturnSubjectAndBothBodies()
    {
        // Arrange
        var template = EmailTemplateSamples.ResetTemplate();

        // Act
        var result = template.Render(EmailTemplateSamples.ResetContext(), allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("Reinitialisez votre mot de passe", result.Value.Subject),
            () => Assert.Contains("Lien : " + EmailTemplateSamples.ResetUrl + " (60 minutes)", result.Value.TextBody),
            () => Assert.Contains("href=\"https://app.example.test/password-reset/confirm?email=a%40example.test&amp;token=abc\"", result.Value.HtmlBody),
            () => Assert.DoesNotContain("{{", result.Value.HtmlBody + result.Value.TextBody));
    }

    [Fact]
    public void Render_WhenCalledTwiceWithSameInputs_ShouldReturnSameOutputAndKeepTemplateUnchanged()
    {
        // Arrange
        var template = EmailTemplateSamples.ResetTemplate();
        var context = EmailTemplateSamples.ResetContext();

        // Act
        var first = template.Render(context, allowHttpLinks: false);
        var second = template.Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(first.Value, second.Value),
            () => Assert.Contains("{{recovery_url}}", template.TextBody),
            () => Assert.Equal(2, context.Values.Count));
    }

    [Fact]
    public void Render_WhenRequiredKeyIsMissing_ShouldFailWithKeyMissing()
    {
        // Arrange
        var context = EmailTemplateSamples.Context(("recovery_url", EmailTemplateSamples.ResetUrl));

        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.KeyMissing, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenContextKeyIsNotDeclared_ShouldFailWithKeyUndeclared()
    {
        // Arrange
        var context = EmailTemplateSamples.Context(
            ("recovery_url", EmailTemplateSamples.ResetUrl),
            ("validity_duration", "60 minutes"),
            ("extra", "value"));

        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.KeyUndeclared, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenKeyDiffersOnlyByCase_ShouldTreatItAsMissing()
    {
        // Arrange
        var context = EmailTemplateSamples.Context(
            ("Recovery_Url", EmailTemplateSamples.ResetUrl),
            ("validity_duration", "60 minutes"));

        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.KeyUndeclared, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenValueContainsPlaceholderSyntax_ShouldInsertItLiterally()
    {
        // Arrange
        var context = EmailTemplateSamples.ResetContext(validity: "{{recovery_url}}");

        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Contains("({{recovery_url}})", result.Value.TextBody));
    }

    [Fact]
    public void Render_WhenValueHasMarkup_ShouldEncodeForHtmlButNotForText()
    {
        // Arrange
        var template = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordChanged,
            "x",
            "Sujet",
            "Modifie le {{changed_at}}",
            "<p>{{changed_at}}</p>",
            EmailTemplateSamples.ChangedKeys,
            1).Value;
        var context = EmailTemplateSamples.Context(("changed_at", "<b>Tom & Jerry</b>"));

        // Act
        var result = template.Render(context, allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("<p>&lt;b&gt;Tom &amp; Jerry&lt;/b&gt;</p>", result.Value.HtmlBody),
            () => Assert.Equal("Modifie le <b>Tom & Jerry</b>", result.Value.TextBody));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path")]
    [InlineData("ftp://app.example.test/x")]
    public void Render_WhenLinkIsNotAbsoluteHttpUrl_ShouldFailWithUrlInvalid(string url)
    {
        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(EmailTemplateSamples.ResetContext(url: url), allowHttpLinks: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.UrlInvalid, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenLinkIsHttpOutsideDevelopment_ShouldFailWithUrlInvalid()
    {
        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(
            EmailTemplateSamples.ResetContext(url: "http://app.example.test/password-reset/confirm"),
            allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.UrlInvalid, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenLinkIsHttpInDevelopment_ShouldSucceed()
    {
        // Act
        var result = EmailTemplateSamples.ResetTemplate().Render(
            EmailTemplateSamples.ResetContext(url: "http://localhost:5103/password-reset/confirm"),
            allowHttpLinks: true);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Render_WhenSubjectWouldContainLineBreak_ShouldFailWithSubjectNewline()
    {
        // Arrange
        var template = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordChanged,
            "x",
            "Sujet\r\nBcc: attacker@example.test",
            "Modifie le {{changed_at}}",
            "<p>{{changed_at}}</p>",
            EmailTemplateSamples.ChangedKeys,
            1).Value;

        // Act
        var result = template.Render(EmailTemplateSamples.Context(("changed_at", "01/01/2026")), allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.SubjectNewline, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Render_WhenValueInSubjectContainsLineBreak_ShouldFailWithSubjectNewline()
    {
        // Arrange
        var template = EmailTemplate.Create(
            EmailTemplateIds.Definitions,
            EmailTemplateIds.PasswordChanged,
            "x",
            "Modifie {{changed_at}}",
            "Modifie le {{changed_at}}",
            "<p>{{changed_at}}</p>",
            EmailTemplateSamples.ChangedKeys,
            1).Value;

        // Act
        var result = template.Render(EmailTemplateSamples.Context(("changed_at", "x\ny")), allowHttpLinks: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.SubjectNewline, EmailingErrors.CodeOf(result.Errors[0])));
    }
}
