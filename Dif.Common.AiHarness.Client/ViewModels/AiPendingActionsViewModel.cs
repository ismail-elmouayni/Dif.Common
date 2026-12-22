using Dif.Common.AiHarness.Client.Session;
using Dif.Common.AiHarness.Client.Texts;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The actions of the caller waiting for a confirmation in a tenant. The list feeds the pending count of the shared <see cref="AiChatSession"/>
/// (the header badge), the dialog of a host object shows the actions that target it, and one action is opened for its confirmation.
/// </summary>
public sealed class AiPendingActionsViewModel : AiViewModelBase
{
    private readonly IAiHarnessClient _client;
    private readonly AiChatSession? _session;

    public AiPendingActionsViewModel(IAiHarnessClient client, IAiTexts texts, AiChatSession? session = null)
        : base(texts)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _session = session;
    }

    /// <summary>The pending actions of the tenant, oldest first (at most the first 200 the server returns).</summary>
    public IReadOnlyList<PendingAiActionDto> Items { get; private set; } = [];

    /// <summary>The exact number of pending actions of the caller in the tenant.</summary>
    public int Count { get; private set; }

    public bool Loading { get; private set; }

    public string? Error { get; private set; }

    /// <summary>The action opened for its confirmation, or null when the list is shown.</summary>
    public Guid? OpenedActionId { get; private set; }

    /// <summary>Reads the pending actions of the tenant and updates the shared pending count.</summary>
    public async Task LoadAsync(Guid tenantId, CancellationToken ct = default)
    {
        Loading = true;
        Error = null;
        Refresh();
        try
        {
            var result = await _client.ListPendingActionsAsync(tenantId, ct);
            if (result.IsSuccess && result.Value is { } value)
            {
                Items = value.Items;
                Count = value.Count;
                _session?.SetPendingCount(Count);
            }
            else
            {
                Error = Failure(result, "common.unavailable", "pending.loadError");
            }
        }
        finally
        {
            Loading = false;
            Refresh();
        }
    }

    /// <summary>The pending actions that target one host object, oldest first.</summary>
    public IReadOnlyList<PendingAiActionDto> ItemsFor(Guid targetRefId) =>
        Items.Where(item => item.TargetRefId == targetRefId).OrderBy(item => item.CreatedAt).ToList();

    /// <summary>Opens an action for its confirmation.</summary>
    public void Open(Guid actionId)
    {
        OpenedActionId = actionId;
        Refresh();
    }

    /// <summary>Back to the list of the actions.</summary>
    public void Back()
    {
        OpenedActionId = null;
        Refresh();
    }

    /// <summary>A single action is opened at once; several actions need an explicit choice.</summary>
    public void OpenIfSingle(IReadOnlyList<PendingAiActionDto> actions)
    {
        if (OpenedActionId is null && actions.Count == 1)
        {
            Open(actions[0].Id);
        }
    }
}
