namespace Dif.Common.Emailing.Infrastructure.Templates;

using System.Text.Json;
using System.Text.Json.Serialization;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Logging;

/// <summary>
/// The JSON template catalog. The file is loaded once and kept as an immutable snapshot. Updates run one at
/// a time: the new content is written to a temporary file and moved over the catalog, and only then the snapshot is swapped, so a failed
/// write leaves the previous valid catalog active. A missing file is seeded from the catalog of the host; an invalid file is never replaced.
/// </summary>
public sealed partial class JsonEmailTemplateCatalog : IEmailTemplateCatalog, IDisposable
{
    private const int _schemaVersion = 1;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly string _path;
    private readonly EmailTemplateDefinitions _definitions;
    private readonly Func<Stream>? _seed;
    private readonly ILogger<JsonEmailTemplateCatalog> _logger;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile Result<EmailTemplateSnapshot> _state;

    public JsonEmailTemplateCatalog(EmailCatalogOptions options, EmailingOptions emailing, ILogger<JsonEmailTemplateCatalog> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(emailing);
        _path = Path.GetFullPath(options.TemplatesPath);
        _definitions = emailing.Templates;
        _seed = emailing.SeedCatalog;
        _logger = logger;
        _state = Load();
    }

    public void Dispose() => _writeLock.Dispose();

    public Result<EmailTemplateSnapshot> Current => _state;

    public async Task<Result<EmailTemplate>> UpdateAsync(EmailTemplate updated, int expectedVersion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(updated);
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var current = _state;
            if (current.IsFailed)
            {
                return Result.Fail<EmailTemplate>(current.Errors);
            }

            var templates = current.Value.Templates.ToList();
            var index = templates.FindIndex(template => template.Id == updated.Id);
            if (index < 0)
            {
                return Result.Fail<EmailTemplate>(EmailingErrors.Problem(EmailingErrors.TemplateNotFound, "The email template was not found."));
            }

            if (templates[index].Version != expectedVersion)
            {
                return Result.Fail<EmailTemplate>(EmailingErrors.Problem(EmailingErrors.VersionConflict, "The template changed since it was read."));
            }

            templates[index] = updated;
            var written = await WriteAtomicallyAsync(templates, cancellationToken);
            if (written.IsFailed)
            {
                return Result.Fail<EmailTemplate>(written.Errors);
            }

            _state = Result.Ok(new EmailTemplateSnapshot(templates));
            return Result.Ok(updated);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private Result<EmailTemplateSnapshot> Load()
    {
        if (!File.Exists(_path))
        {
            var seeded = Seed();
            if (seeded.IsFailed)
            {
                return Result.Fail<EmailTemplateSnapshot>(seeded.Errors);
            }
        }

        string json;
        try
        {
            json = File.ReadAllText(_path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogUnavailable(_logger, exception.GetType().Name);
            return Result.Fail<EmailTemplateSnapshot>(EmailingErrors.Problem(EmailingErrors.CatalogUnavailable, "The email template catalog cannot be read."));
        }

        return Parse(json);
    }

    /// <summary>Writes the seed of the host to a temporary file and moves it into place, so a crash never leaves a partial catalog.</summary>
    private Result Seed()
    {
        if (_seed is null)
        {
            LogUnavailable(_logger, "NoSeed");
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.CatalogUnavailable, "The email template catalog is missing and the host declares no seed."));
        }

        var temporary = TemporaryPathFor(_path);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(temporary, ReadSeed(_seed));
            File.Move(temporary, _path, overwrite: false);
            return Result.Ok();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogUnavailable(_logger, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.CatalogUnavailable, "The email template catalog cannot be created."));
        }
        finally
        {
            DeleteTemporary(temporary);
        }
    }

    private async Task<Result> WriteAtomicallyAsync(IReadOnlyList<EmailTemplate> templates, CancellationToken cancellationToken)
    {
        var temporary = TemporaryPathFor(_path);
        try
        {
            await File.WriteAllTextAsync(temporary, Serialize(templates), cancellationToken);
            File.Move(temporary, _path, overwrite: true);
            return Result.Ok();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogWriteFailed(_logger, exception.GetType().Name);
            return Result.Fail(EmailingErrors.Problem(EmailingErrors.CatalogWriteFailed, "The email template catalog could not be saved; the previous version stays active."));
        }
        finally
        {
            DeleteTemporary(temporary);
        }
    }

    private static string TemporaryPathFor(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";

    /// <summary>Removes a leftover temporary file. A cleanup failure must not hide the error that caused the write to fail.</summary>
    private static void DeleteTemporary(string temporary)
    {
        try
        {
            File.Delete(temporary);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The original failure is reported by the caller; the stray temporary file is harmless.
        }
    }

    private Result<EmailTemplateSnapshot> Parse(string json)
    {
        StoredCatalog? stored;
        try
        {
            stored = JsonSerializer.Deserialize<StoredCatalog>(json, _json);
        }
        catch (JsonException)
        {
            return Invalid("The catalog is not valid JSON.");
        }

        if (stored is null || stored.SchemaVersion != _schemaVersion || stored.Templates is null)
        {
            return Invalid("The catalog schema version is not supported.");
        }

        var ids = stored.Templates.Select(template => template.Id).ToList();
        if (ids.Any(id => id is null) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
        {
            return Invalid("Template identifiers must be present and unique.");
        }

        var templates = new List<EmailTemplate>();
        foreach (var entry in stored.Templates)
        {
            if (entry.Name is null || entry.Subject is null || entry.TextBody is null || entry.HtmlBody is null || entry.RequiredKeys is null || entry.Version is null)
            {
                return Invalid($"Template '{entry.Id}' is incomplete.");
            }

            // The credential-marker rule lives in EmailTemplate.Create, shared with the update path.
            var template = EmailTemplate.Create(_definitions, entry.Id!, entry.Name, entry.Subject, entry.TextBody, entry.HtmlBody, entry.RequiredKeys, entry.Version.Value);
            if (template.IsFailed)
            {
                return Invalid($"Template '{entry.Id}' is invalid ({EmailingErrors.CodeOf(template.Errors[0])}).");
            }

            templates.Add(template.Value);
        }

        var missing = _definitions.Select(definition => definition.Id).FirstOrDefault(required => !templates.Any(template => template.Id == required));
        if (missing is not null)
        {
            return Invalid($"Required template '{missing}' is missing.");
        }

        var ordered = _definitions.Select(definition => templates.Single(template => template.Id == definition.Id)).ToList();
        return Result.Ok(new EmailTemplateSnapshot(ordered));
    }

    private static Result<EmailTemplateSnapshot> Invalid(string message) =>
        Result.Fail<EmailTemplateSnapshot>(EmailingErrors.Problem(EmailingErrors.CatalogInvalid, message));

    private static string Serialize(IReadOnlyList<EmailTemplate> templates)
    {
        var stored = new StoredCatalog
        {
            SchemaVersion = _schemaVersion,
            Templates = templates.Select(template => new StoredTemplate
            {
                Id = template.Id,
                Name = template.Name,
                Subject = template.Subject,
                TextBody = template.TextBody,
                HtmlBody = template.HtmlBody,
                RequiredKeys = template.RequiredKeys.ToArray(),
                Version = template.Version,
            }).ToList(),
        };
        return JsonSerializer.Serialize(stored, _json);
    }

    private static string ReadSeed(Func<Stream> seed)
    {
        using var stream = seed();
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [LoggerMessage(EventId = 2301, Level = LogLevel.Error, Message = "The email template catalog cannot be read ({Reason}).")]
    private static partial void LogUnavailable(ILogger logger, string reason);

    [LoggerMessage(EventId = 2302, Level = LogLevel.Error, Message = "The email template catalog write failed ({Reason}); the previous catalog stays active.")]
    private static partial void LogWriteFailed(ILogger logger, string reason);

    private sealed class StoredCatalog
    {
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonPropertyName("templates")]
        public List<StoredTemplate>? Templates { get; set; }
    }

    private sealed class StoredTemplate
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("subject")]
        public string? Subject { get; set; }

        [JsonPropertyName("textBody")]
        public string? TextBody { get; set; }

        [JsonPropertyName("htmlBody")]
        public string? HtmlBody { get; set; }

        [JsonPropertyName("requiredKeys")]
        public string[]? RequiredKeys { get; set; }

        [JsonPropertyName("version")]
        public int? Version { get; set; }
    }
}
