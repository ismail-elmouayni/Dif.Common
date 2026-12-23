namespace Dif.Common.AiHarness.Client.Session;

/// <summary>
/// The shared state of the assistant panel and its header entry: whether the panel is open, the tenant it belongs to, and the number of
/// confirmations waiting for the member. <see cref="Generation"/> changes each time the tenant changes, so an answer that comes back after a
/// tenant change is recognised and dropped (a conversation is never shown or reused across tenants).
/// </summary>
public sealed class AiChatSession
{
    private int _pendingCount;

    /// <summary>True while the assistant panel is open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The tenant the panel works on, or null when none is selected.</summary>
    public Guid? TenantId { get; private set; }

    /// <summary>Changes each time <see cref="TenantId"/> changes. Answers carry the generation they were asked for.</summary>
    public int Generation { get; private set; }

    /// <summary>The number of AI actions awaiting the member's confirmation in the current tenant.</summary>
    public int PendingCount => _pendingCount;

    /// <summary>Raised when any of the state above changes.</summary>
    public event Action? Changed;

    /// <summary>Raised when a confirmation was decided in the tenant: the owner of the count reads it again (the header button).</summary>
    public event Action? PendingChanged;

    /// <summary>Raised after the saved policy or provider connections change; the header reads their availability again.</summary>
    public event Action? ConfigurationChanged;

    public void NotifyConfigurationChanged() => ConfigurationChanged?.Invoke();

    /// <summary>Tells the subscribers that the pending confirmations changed (a decision was taken), so that the count is read again.</summary>
    public void NotifyPendingChanged() => PendingChanged?.Invoke();

    public void Open()
    {
        if (IsOpen)
        {
            return;
        }

        IsOpen = true;
        Changed?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        Changed?.Invoke();
    }

    public void Toggle()
    {
        IsOpen = !IsOpen;
        Changed?.Invoke();
    }

    /// <summary>Selects the tenant. A different tenant starts a new generation.</summary>
    public void SetTenant(Guid? tenantId)
    {
        if (TenantId == tenantId)
        {
            return;
        }

        TenantId = tenantId;
        Generation++;
        Changed?.Invoke();
    }

    /// <summary>Sets the number of pending confirmations (never negative).</summary>
    public void SetPendingCount(int count)
    {
        var value = Math.Max(0, count);
        if (value == _pendingCount)
        {
            return;
        }

        _pendingCount = value;
        Changed?.Invoke();
    }
}
