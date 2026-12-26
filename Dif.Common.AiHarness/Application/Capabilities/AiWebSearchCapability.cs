using System.Text.RegularExpressions;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>
/// Builds the capability by which the assistant searches the web with the user's own provider. The host gives the names and the family (so the tenant
/// policy governs it); the harness runs the search, once per user message, and refuses a question that carries an e-mail address or a phone number.
/// </summary>
public static partial class AiWebSearchCapability
{
    public const string QuestionArgument = "question";

    public const int MaxQuestionLength = 200;

    public static AiCapability Create(string name, string description, string questionDescription, AiCapabilityFamily family, string? countryCode = null) =>
        new(
            name,
            description,
            AiSchema.ForObject(AiSchemaField.Text(QuestionArgument, questionDescription, required: true, maxLength: MaxQuestionLength)),
            family,
            AiEffectLevel.Read,
            AiRequiredRight.Read,
            call => SearchAsync(call, countryCode))
        {
            RequiresWebSearch = true,
        };

    private static async Task<Result<object>> SearchAsync(AiCapabilityCall call, string? countryCode)
    {
        var question = call.Args.Text(QuestionArgument).Trim();
        if (question.Length is 0 or > MaxQuestionLength)
        {
            throw new AiArgumentException(QuestionArgument, $"{QuestionArgument} must have 1 to {MaxQuestionLength} characters.");
        }

        if (EmailPattern().IsMatch(question) || PhonePattern().IsMatch(question))
        {
            throw new AiArgumentException(QuestionArgument, $"{QuestionArgument} must not contain an e-mail address or a phone number. Nothing was sent.");
        }

        return call.WebSearch is null
            ? Result.Fail<object>("Web search is not available here.")
            : await call.WebSearch.SearchAsync(question, countryCode, call.CancellationToken);
    }

    [GeneratedRegex(@"[^\s@]+@[^\s@]+\.[^\s@]+", RegexOptions.None, matchTimeoutMilliseconds: 200)]
    private static partial Regex EmailPattern();

    /// <summary>An international number, or a French one: a product reference such as « 625678 9022 » is not a phone number.</summary>
    [GeneratedRegex(@"(?<!\d)(?:\+\d(?:[ .-]?\d){7,}|0[1-9](?:[ .-]?\d{2}){4})(?!\d)", RegexOptions.None, matchTimeoutMilliseconds: 200)]
    private static partial Regex PhonePattern();
}
