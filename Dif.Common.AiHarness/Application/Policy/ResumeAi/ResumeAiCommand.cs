using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Policy.ResumeAi;

/// <summary>Resumes the assistant of the tenant after a suspension. Transactional.</summary>
public sealed record ResumeAiCommand(Guid TenantId) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(ResumeAiCommand);
}
