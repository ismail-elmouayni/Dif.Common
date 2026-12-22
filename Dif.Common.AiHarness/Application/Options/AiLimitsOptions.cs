namespace Dif.Common.AiHarness.Application.Options;

/// <summary>Usage limits of the assistant (<c>Ai:Limits</c>). Defaults are the v1 values of the harness.</summary>
public sealed class AiLimitsOptions
{
    public int MaxToolCallsPerTurn { get; set; } = 8;

    public int TurnTimeoutSeconds { get; set; } = 60;

    public int ToolResultMaxChars { get; set; } = 20_000;

    public int ConfirmationTtlMinutes { get; set; } = 30;

    public int MaxArgumentBytes { get; set; } = 16_384;

    public int MaxOutputTokens { get; set; } = 2048;

    public int MaxHistoryMessages { get; set; } = 40;
}
