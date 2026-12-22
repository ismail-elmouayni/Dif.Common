namespace Dif.Common.AiHarness.Local;

/// <summary>
/// The engine endpoint of the local assistant (<c>Ai:Local</c>, the same section as the model options). The service credential is a platform secret:
/// it is set from the secret store or the environment only, and it is never returned, logged, audited or put in a prompt.
/// </summary>
public sealed class LocalAiEngineOptions
{
    public const string SectionName = "Ai:Local";

    public bool Enabled { get; set; }

    /// <summary>Base address of the engine's OpenAI-compatible API, reached from the API process. Absolute http or https only.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>The engine's service credential, sent as <c>Authorization: Bearer</c> to the engine client only.</summary>
    public string ServiceCredential { get; set; } = string.Empty;

    /// <summary>The digest-pinned engine image, documentation and AppHost input only (the API never pulls it).</summary>
    public string Image { get; set; } = string.Empty;

    /// <summary>Name of the inference engine shown in the status (llama.cpp-server by default).</summary>
    public string Engine { get; set; } = "llama.cpp-server";

    public int TimeoutSeconds { get; set; } = 65;
}
