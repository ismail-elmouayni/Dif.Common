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

    /// <summary>The images one turn may show to the model, all tool calls together. Images cost many tokens.</summary>
    public int MaxImagesPerTurn { get; set; } = 5;

    /// <summary>The largest image a tool may return. A tool result over this size, or over the image count, fails.</summary>
    public int MaxImageBytes { get; set; } = 3_500_000;

    /// <summary>The time one web search may take. It is part of the turn, so it stays below <see cref="TurnTimeoutSeconds"/>.</summary>
    public int WebSearchTimeoutSeconds { get; set; } = 35;

    /// <summary>The output limit of the search call. The number of searches is not an option: one per user message.</summary>
    public int MaxWebSearchOutputTokens { get; set; } = 4096;
}
