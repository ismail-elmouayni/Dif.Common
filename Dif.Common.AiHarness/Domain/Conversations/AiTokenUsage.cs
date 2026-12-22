using System.Globalization;
using Dif.Common.AiHarness.Domain;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Conversations;

/// <summary>Tokens a user consumed through the assistant in one calendar month, used for the optional monthly budget.</summary>
public sealed class AiTokenUsage
{
    public Guid UserId { get; private set; }

    /// <summary>The month as <c>yyyy-MM</c>.</summary>
    public string Month { get; private set; } = string.Empty;

    public long Tokens { get; private set; }

    // Parameterless constructor reserved for persistence materialization; use Create.
    private AiTokenUsage()
    {
    }

    public static Result<AiTokenUsage> Create(Guid userId, string month)
    {
        if (!DateOnly.TryParseExact($"{month}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            return Result.Fail<AiTokenUsage>(AiErrors.InvalidMonth());
        }

        return Result.Ok(new AiTokenUsage { UserId = userId, Month = month });
    }

    /// <summary>The month key of an instant, in UTC.</summary>
    public static string MonthOf(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public Result Add(long tokens)
    {
        if (tokens < 0)
        {
            return Result.Fail(AiErrors.NegativeTokens());
        }

        Tokens += tokens;
        return Result.Ok();
    }

    /// <summary>True when a budget is set and the usage has reached it.</summary>
    public bool IsOver(int? budget) => budget is { } limit && Tokens >= limit;
}
