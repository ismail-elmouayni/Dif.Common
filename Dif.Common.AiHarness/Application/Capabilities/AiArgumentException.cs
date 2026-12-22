namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>A model argument is missing or has the wrong type. The executor turns it into an <c>invalid_arguments</c> refusal.</summary>
public sealed class AiArgumentException(string argumentName, string message)
    : Exception(message)
{
    public string ArgumentName { get; } = argumentName;
}
