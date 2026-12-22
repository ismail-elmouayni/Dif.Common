using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>
/// A unit of work without a database. Transactions are no-ops that always commit; the save count lets a test prove that a handler persisted its changes.
/// </summary>
public sealed class InMemoryAiUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public bool IsActive { get; private set; }

    public Task<IAtomicTransaction> BeginAsync(CancellationToken cancellationToken = default)
    {
        IsActive = true;
        return Task.FromResult<IAtomicTransaction>(new NoOpTransaction(this));
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }

    private sealed class NoOpTransaction(InMemoryAiUnitOfWork owner) : IAtomicTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            owner.IsActive = false;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            owner.IsActive = false;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            owner.IsActive = false;
            return ValueTask.CompletedTask;
        }
    }
}
