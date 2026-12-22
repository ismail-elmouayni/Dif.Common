using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>A catalog model as offered to the user. <see cref="Compatible"/> is the pre-flag only; the connection probe confirms it.</summary>
public sealed record AiCatalogModel(AiProviderId Provider, string ModelId, string DisplayName, bool Compatible, bool Provisional = false);

/// <summary>
/// The optional configured catalog (<c>Ai:Models</c>): display labels, a tool-calling pre-flag and a deny list. It is not required: the models a user
/// can choose come from the provider's live list for the user's key, and only the connection probe confirms tool calling. The platform-managed local
/// model comes from <c>Ai:Local</c> and is listed only when offered.
/// </summary>
public sealed class AiModelCatalog
{
    private readonly IReadOnlyList<(AiProviderId Provider, AiCatalogEntry Entry)> _entries;
    private readonly LocalAiModelOptions? _local;
    private readonly AiProviderId? _localProvider;

    public AiModelCatalog(AiModelCatalogOptions options, LocalAiModelOptions? local = null, AiProviderId? localProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _entries = options.Models
            .Select(entry => (AiProviderId.TryParse(entry.Provider, out var id) ? id : throw new ArgumentException($"Unknown provider {entry.Provider}."), entry))
            .ToList();
        _local = local;
        _localProvider = localProvider;
    }

    /// <summary>Every configured model, with its pre-flag as compatibility, then the local model when it is offered.</summary>
    public IReadOnlyList<AiCatalogModel> List()
    {
        var models = _entries
            .Select(item => new AiCatalogModel(
                item.Provider,
                item.Entry.ModelId,
                item.Entry.DisplayName ?? item.Entry.ModelId,
                item.Entry.SupportsToolCalling == true))
            .ToList();
        if (_local is { Offered: true } && _localProvider is { } localProvider)
        {
            models.Add(LocalModel(_local, localProvider));
        }

        return models;
    }

    /// <summary>The configured label of a model, or its id when no label is configured.</summary>
    public string DisplayNameOf(AiProviderId provider, string modelId)
    {
        if (_local is { Offered: true } && _localProvider is { } localProvider && provider.Equals(localProvider) && _local.Model.Id == modelId)
        {
            return LocalModel(_local, localProvider).DisplayName;
        }

        return _entries.FirstOrDefault(item => item.Provider.Equals(provider) && item.Entry.ModelId == modelId).Entry?.DisplayName ?? modelId;
    }

    /// <summary>False only when the configuration denies the model (<c>SupportsToolCalling: false</c>). Any other model is allowed.</summary>
    public bool IsAllowed(AiProviderId provider, string modelId) =>
        !_entries.Any(item => item.Provider.Equals(provider)
            && item.Entry.ModelId == modelId
            && item.Entry.SupportsToolCalling == false);

    private static AiCatalogModel LocalModel(LocalAiModelOptions local, AiProviderId provider)
    {
        var name = string.IsNullOrWhiteSpace(local.Model.DisplayName) ? local.Model.Id : local.Model.DisplayName;
        return new AiCatalogModel(provider, local.Model.Id, name, local.Compatible, Provisional: !local.Compatible);
    }
}
