namespace Dif.Common.Auth.Web.Components.Views;

using System.ComponentModel.DataAnnotations;
using Dif.Common.Auth.Contracts.Texts;
using Microsoft.Extensions.DependencyInjection;

/// <summary>A required field whose message is an <see cref="IAuthTexts"/> key.</summary>
/// <remarks>It derives from <see cref="RequiredAttribute"/>, which the validator checks first: an empty field shows one message only.</remarks>
internal sealed class AuthRequiredAttribute(string key) : RequiredAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        IsValid(value) ? ValidationResult.Success : validationContext.Refuse(key);
}

/// <summary>An email address whose message is an <see cref="IAuthTexts"/> key.</summary>
internal sealed class AuthEmailAttribute(string key) : ValidationAttribute
{
    private static readonly EmailAddressAttribute _rule = new();

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        _rule.IsValid(value) ? ValidationResult.Success : validationContext.Refuse(key);
}

/// <summary>A maximum length whose message is an <see cref="IAuthTexts"/> key.</summary>
internal sealed class AuthMaximumLengthAttribute(int maximumLength, string key) : StringLengthAttribute(maximumLength)
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        IsValid(value) ? ValidationResult.Success : validationContext.Refuse(key);
}

internal static class AuthValidationMessages
{
    public static ValidationResult Refuse(this ValidationContext context, string key) =>
        new(context.GetRequiredService<IAuthTexts>()[key], context.MemberName is { } member ? [member] : null);
}
