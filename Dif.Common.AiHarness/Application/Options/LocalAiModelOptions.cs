using Dif.Common.AiHarness.Domain.Local;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// The local assistant (<c>Ai:Local</c>): a platform-managed model that needs no user key. It is offered only when enabled, and it is compatible only
/// once its selection is validated and pinned to a revision and a digest.
/// </summary>
public sealed class LocalAiModelOptions
{
    public const string Pending = "PENDING";

    public bool Enabled { get; set; }

    public LocalAiModelSettings Model { get; set; } = new();

    public LocalAiSelection Selection { get; set; } = LocalAiSelection.Provisional;

    public string? SelectionRef { get; set; }

    public bool EvaluationMode { get; set; }

    public int MaxConcurrentTurns { get; set; } = 1;

    public int QueueMax { get; set; } = 4;

    public int QueueTimeoutSeconds { get; set; } = 30;

    public int ContextTokens { get; set; } = 8192;

    public LocalAiInferenceOptions Inference { get; set; } = new();

    public LocalAiProbeOptions Probe { get; set; } = new();

    public bool Offered => Enabled;

    public bool Pinned => IsPinned(Model.Revision) && IsPinned(Model.Sha256);

    public bool Compatible =>
        Selection == LocalAiSelection.Validated && Pinned && !string.IsNullOrWhiteSpace(SelectionRef);

    public bool CanStartConversation => Offered && (Compatible || EvaluationMode);

    public Result<LocalModelRef> ModelRef => LocalModelRef.Create(Model.Id, Model.Revision, Model.Quantization);

    private static bool IsPinned(string? value) =>
        !string.IsNullOrWhiteSpace(value) && !string.Equals(value, Pending, StringComparison.Ordinal);
}

/// <summary>How the local model was selected.</summary>
public enum LocalAiSelection
{
    Provisional,
    Validated,
}

public sealed class LocalAiModelSettings
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Revision { get; set; } = LocalAiModelOptions.Pending;

    public string Quantization { get; set; } = string.Empty;

    public string Sha256 { get; set; } = LocalAiModelOptions.Pending;

    public string Source { get; set; } = string.Empty;
}

public sealed class LocalAiInferenceOptions
{
    public double Temperature { get; set; }

    public int Seed { get; set; } = 42;

    public int MaxOutputTokens { get; set; } = 1024;
}

public sealed class LocalAiProbeOptions
{
    public int SuccessCacheSeconds { get; set; } = 15;

    public int FailureCacheSeconds { get; set; } = 3;

    public List<string> MemoryErrorMarkers { get; set; } = ["out of memory", "failed to allocate"];
}
