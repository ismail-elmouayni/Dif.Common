using Dif.Common.AiHarness.Application.Options;

namespace Dif.Common.AiHarness.Local;

/// <summary>
/// Startup rules of <c>Ai:Local</c>. Disabled options are never checked. Enabled options need a complete model reference; an unpinned model is only
/// accepted in evaluation mode; a validated selection needs a pin and a selection reference.
/// </summary>
public static class LocalAiModelOptionsValidator
{
    public static IReadOnlyList<string> Validate(LocalAiModelOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = new List<string>();
        if (!options.Enabled)
        {
            return errors;
        }

        if (string.IsNullOrWhiteSpace(options.Model.Id))
        {
            errors.Add("Ai:Local:Model:Id is required when Ai:Local:Enabled is true.");
        }

        if (string.IsNullOrWhiteSpace(options.Model.Quantization))
        {
            errors.Add("Ai:Local:Model:Quantization is required when Ai:Local:Enabled is true.");
        }

        if (!options.Pinned && !options.EvaluationMode)
        {
            errors.Add("Ai:Local:Model:Revision and Ai:Local:Model:Sha256 must be pinned, or Ai:Local:EvaluationMode must be enabled.");
        }

        if (options.Selection == LocalAiSelection.Validated && (!options.Pinned || string.IsNullOrWhiteSpace(options.SelectionRef)))
        {
            errors.Add("Ai:Local:Selection=Validated requires a pinned model and Ai:Local:SelectionRef.");
        }

        if (!string.IsNullOrWhiteSpace(options.Model.Id) && !string.IsNullOrWhiteSpace(options.Model.Quantization) && options.ModelRef.IsFailed)
        {
            errors.Add("The local model reference is invalid (identifier, revision or quantization).");
        }

        if (options.MaxConcurrentTurns < 1)
        {
            errors.Add("Ai:Local:MaxConcurrentTurns must be at least 1.");
        }

        if (options.QueueMax < 0 || options.QueueTimeoutSeconds < 1)
        {
            errors.Add("Ai:Local:QueueMax must be zero or positive and Ai:Local:QueueTimeoutSeconds at least 1.");
        }

        if (options.ContextTokens < 1024)
        {
            errors.Add("Ai:Local:ContextTokens must be at least 1024.");
        }

        if (options.Inference.MaxOutputTokens < 1 || options.Inference.Temperature is < 0 or > 2)
        {
            errors.Add("Ai:Local:Inference needs MaxOutputTokens >= 1 and Temperature between 0 and 2.");
        }

        return errors;
    }
}
