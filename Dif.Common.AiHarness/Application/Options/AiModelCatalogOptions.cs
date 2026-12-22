namespace Dif.Common.AiHarness.Application.Options;

/// <summary>The optional allow list and the display labels of the models (<c>Ai:Models</c>). An empty list accepts any model that passes the probe.</summary>
public sealed class AiModelCatalogOptions
{
    public List<AiCatalogEntry> Models { get; set; } = [];
}

/// <summary>One configured model: its provider identifier, its id, an optional label and an optional tool-calling pre-flag.</summary>
public sealed class AiCatalogEntry
{
    public string Provider { get; set; } = string.Empty;

    public string ModelId { get; set; } = string.Empty;

    public string? DisplayName { get; set; }

    public bool? SupportsToolCalling { get; set; }
}
