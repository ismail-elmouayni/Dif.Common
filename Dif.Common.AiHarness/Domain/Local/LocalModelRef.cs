using Dif.Common.ResultExtensions;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Local;

/// <summary>
/// Reference of a local model: <c>id@revision/quantization</c>. The version and quantization stay in every audit row without a schema change.
/// </summary>
public sealed record LocalModelRef
{
    /// <summary>Longest reference the model columns hold.</summary>
    public const int MaxLength = 128;

    private const char _revisionSeparator = '@';
    private const char _quantizationSeparator = '/';

    private LocalModelRef(string id, string revision, string quantization)
    {
        Id = id;
        Revision = revision;
        Quantization = quantization;
    }

    public string Id { get; }

    public string Revision { get; }

    public string Quantization { get; }

    public static Result<LocalModelRef> Create(string? id, string? revision, string? quantization)
    {
        var parts = new[] { ("id", id), ("revision", revision), ("quantization", quantization) };
        foreach (var (name, value) in parts)
        {
            if (!IsValidPart(value))
            {
                return Result.Fail<LocalModelRef>(AiErrors.LocalModelRefPart(name));
            }
        }

        var reference = $"{id}{_revisionSeparator}{revision}{_quantizationSeparator}{quantization}";
        if (reference.Length > MaxLength)
        {
            return Result.Fail<LocalModelRef>(AiErrors.LocalModelRefTooLong(MaxLength));
        }

        return Result.Ok(new LocalModelRef(id!, revision!, quantization!));
    }

    /// <summary>Parses <c>id@revision/quantization</c>. Separators are not allowed inside a part, so the split is unambiguous.</summary>
    public static Result<LocalModelRef> Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Fail<LocalModelRef>(AiErrors.LocalModelRefFormat());
        }

        var revisionSplit = value.Split(_revisionSeparator);
        if (revisionSplit.Length != 2)
        {
            return Result.Fail<LocalModelRef>(AiErrors.LocalModelRefFormat());
        }

        var quantizationSplit = revisionSplit[1].Split(_quantizationSeparator);
        if (quantizationSplit.Length != 2)
        {
            return Result.Fail<LocalModelRef>(AiErrors.LocalModelRefFormat());
        }

        return Create(revisionSplit[0], quantizationSplit[0], quantizationSplit[1]);
    }

    public override string ToString() => $"{Id}{_revisionSeparator}{Revision}{_quantizationSeparator}{Quantization}";

    private static bool IsValidPart(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.All(character => !char.IsControl(character) && character is not (_revisionSeparator or _quantizationSeparator));
}
