namespace Dif.Common.Emailing.Tests.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure.Templates;
using Dif.Common.Emailing.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

public class JsonEmailTemplateCatalogTests
{
    [Fact]
    public void Constructor_WhenFileIsNotJson_ShouldExposeExplicitFailureAndNotReplaceIt()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        File.WriteAllText(directory.File(), "{ not json");

        // Act
        var catalog = Create(directory.File());

        // Assert
        Assert.Multiple(
            () => Assert.True(catalog.Current.IsFailed),
            () => Assert.Equal(EmailingErrors.CatalogInvalid, EmailingErrors.CodeOf(catalog.Current.Errors[0])),
            () => Assert.Equal("{ not json", File.ReadAllText(directory.File())));
    }

    [Theory]
    [InlineData("unsupported-schema")]
    [InlineData("missing-required-template")]
    [InlineData("duplicate-id")]
    [InlineData("secret-in-body")]
    [InlineData("secret-in-subject")]
    [InlineData("secret-in-name")]
    [InlineData("malformed-placeholder")]
    public void Constructor_WhenCatalogViolatesTheSchema_ShouldFailExplicitly(string scenario)
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        File.WriteAllText(directory.File(), CatalogFor(scenario));

        // Act
        var catalog = Create(directory.File());

        // Assert
        Assert.Multiple(
            () => Assert.True(catalog.Current.IsFailed),
            () => Assert.Equal(EmailingErrors.CatalogInvalid, EmailingErrors.CodeOf(catalog.Current.Errors[0])));
    }

    [Fact]
    public void Constructor_WhenFileIsMissing_ShouldSeedThroughATemporaryFileAndLeaveNoStrayFile()
    {
        // Arrange: the seed is written to a temporary file and moved into place, like every other catalog write.
        using var directory = new EmailingTestDirectory();

        // Act
        var catalog = Create(directory.File());

        // Assert
        Assert.Multiple(
            () => Assert.True(catalog.Current.IsSuccess),
            () => Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(directory.File())!, "*.tmp")));
    }

    [Fact]
    public void Constructor_WhenFileAndSeedAreMissing_ShouldFailExplicitlyAndWriteNothing()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();

        // Act
        var catalog = Create(directory.File(), withSeed: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(catalog.Current.IsFailed),
            () => Assert.Equal(EmailingErrors.CatalogUnavailable, EmailingErrors.CodeOf(catalog.Current.Errors[0])),
            () => Assert.False(File.Exists(directory.File())));
    }

    [Fact]
    public async Task UpdateAsync_WhenVersionIsCurrent_ShouldPersistAndSurviveRestart()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        var catalog = Create(directory.File());
        var reset = catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!;
        var updated = reset.WithContent("Reinitialisation", "Nouveau sujet", reset.TextBody, reset.HtmlBody, reset.RequiredKeys).Value;

        // Act
        var saved = await catalog.UpdateAsync(updated, expectedVersion: 1, CancellationToken.None);
        var restarted = Create(directory.File());

        // Assert
        Assert.Multiple(
            () => Assert.True(saved.IsSuccess),
            () => Assert.Equal(2, saved.Value.Version),
            () => Assert.Equal("Nouveau sujet", restarted.Current.Value.Find(EmailTemplateIds.PasswordReset)!.Subject),
            () => Assert.Equal(2, restarted.Current.Value.Find(EmailTemplateIds.PasswordReset)!.Version),
            () => Assert.False(File.Exists(directory.File() + ".tmp")));
    }

    [Fact]
    public void UpdateAsync_WhenContentCarriesACredentialMarker_ShouldNeverReachTheFile_AC29()
    {
        // Arrange: a refused edit cannot be handed to the catalog, so the file and the next start stay valid.
        using var directory = new EmailingTestDirectory();
        var catalog = Create(directory.File());
        var reset = catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!;

        // Act
        var refused = reset.WithContent("Reinitialisation", "Sujet password=x", reset.TextBody, reset.HtmlBody, reset.RequiredKeys);
        var restarted = Create(directory.File());

        // Assert
        Assert.Multiple(
            () => Assert.True(refused.IsFailed),
            () => Assert.Equal(EmailingErrors.SecretDetected, EmailingErrors.CodeOf(refused.Errors[0])),
            () => Assert.True(restarted.Current.IsSuccess),
            () => Assert.Equal(1, restarted.Current.Value.Find(EmailTemplateIds.PasswordReset)!.Version),
            () => Assert.DoesNotContain("password=x", File.ReadAllText(directory.File()), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task UpdateAsync_WhenVersionIsStale_ShouldFailWithConflictAndKeepPreviousCatalog()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        var catalog = Create(directory.File());
        var reset = catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!;
        var updated = reset.WithContent("x", "Sujet", reset.TextBody, reset.HtmlBody, reset.RequiredKeys).Value;

        // Act
        var saved = await catalog.UpdateAsync(updated, expectedVersion: 5, CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(saved.IsFailed),
            () => Assert.Equal("version_conflict", EmailingErrors.CodeOf(saved.Errors[0])),
            () => Assert.Equal(1, catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!.Version));
    }

    [Fact]
    public async Task UpdateAsync_WhenLocationIsReadOnly_ShouldFailAndKeepPreviousSnapshot()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        var catalog = Create(directory.File());
        var reset = catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!;
        var updated = reset.WithContent("x", "Sujet", reset.TextBody, reset.HtmlBody, reset.RequiredKeys).Value;
        File.SetAttributes(directory.File(), FileAttributes.ReadOnly);

        // Act
        var saved = await catalog.UpdateAsync(updated, expectedVersion: 1, CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(saved.IsFailed),
            () => Assert.Equal("catalog_write_failed", EmailingErrors.CodeOf(saved.Errors[0])),
            () => Assert.Equal(1, catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!.Version),
            () => Assert.DoesNotContain(directory.Path, saved.Errors[0].Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task UpdateAsync_WhenTwoWritersUseTheSameVersion_ShouldAcceptOnlyOne()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        var catalog = Create(directory.File());
        var reset = catalog.Current.Value.Find(EmailTemplateIds.PasswordReset)!;
        var first = reset.WithContent("a", "Sujet A", reset.TextBody, reset.HtmlBody, reset.RequiredKeys).Value;
        var second = reset.WithContent("b", "Sujet B", reset.TextBody, reset.HtmlBody, reset.RequiredKeys).Value;

        // Act
        var results = await Task.WhenAll(
            catalog.UpdateAsync(first, 1, CancellationToken.None),
            catalog.UpdateAsync(second, 1, CancellationToken.None));

        // Assert
        Assert.Equal(1, results.Count(result => result.IsSuccess));
    }

    [Fact]
    public async Task Current_WhenSnapshotTakenBeforeUpdate_ShouldNotChange()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        var catalog = Create(directory.File());
        var before = catalog.Current.Value;
        var reset = before.Find(EmailTemplateIds.PasswordReset)!;
        var updated = reset.WithContent("x", "Nouveau", reset.TextBody, reset.HtmlBody, reset.RequiredKeys).Value;

        // Act
        await catalog.UpdateAsync(updated, 1, CancellationToken.None);

        // Assert
        Assert.Equal("Reinitialisez votre mot de passe Compta.AI", before.Find(EmailTemplateIds.PasswordReset)!.Subject);
    }

    [Fact]
    public async Task HealthCheck_WhenCatalogIsInvalid_ShouldReportUnhealthyWithoutDetails()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        File.WriteAllText(directory.File(), "{}");
        var check = new EmailCatalogHealthCheck(Create(directory.File()));

        // Act
        var report = await check.CheckHealthAsync(new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext());

        // Assert
        Assert.Multiple(
            () => Assert.Equal(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy, report.Status),
            () => Assert.DoesNotContain(directory.Path, report.Description ?? string.Empty, StringComparison.Ordinal));
    }

    private static JsonEmailTemplateCatalog Create(string path, bool withSeed = true) =>
        new(new EmailCatalogOptions { TemplatesPath = path }, EmailTemplateIds.Options(withSeed), NullLogger<JsonEmailTemplateCatalog>.Instance);

    private static string CatalogFor(string scenario)
    {
        var valid = EmailTemplateIds.SeedJson();
        return scenario switch
        {
            "unsupported-schema" => valid.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal),
            "missing-required-template" => valid.Replace("\"id\": \"password-changed\"", "\"id\": \"other-template\"", StringComparison.Ordinal),
            "duplicate-id" => valid.Replace("\"id\": \"account-creation\"", "\"id\": \"password-reset\"", StringComparison.Ordinal),
            "secret-in-body" => valid.Replace("{{changed_at}}", "{{changed_at}} password=hunter2", StringComparison.Ordinal),
            "secret-in-subject" => valid.Replace("\"subject\": \"Votre mot de passe Compta.AI a ete modifie\"", "\"subject\": \"Modifie password=hunter2\"", StringComparison.Ordinal),
            "secret-in-name" => valid.Replace("\"name\": \"Mot de passe modifie\"", "\"name\": \"Mot de passe apikey=hunter2\"", StringComparison.Ordinal),
            "malformed-placeholder" => valid.Replace("{{changed_at}}", "{{changed_at", StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };
    }
}
