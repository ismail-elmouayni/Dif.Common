using Dif.Common.AiHarness.Domain.Local;

namespace Dif.Common.AiHarness.Tests.Domain;

public sealed class LocalModelRefFixture
{
    public FluentResults.Result<LocalModelRef> Parse(string? value) => LocalModelRef.Parse(value);

    public FluentResults.Result<LocalModelRef> Create(string? id, string? revision, string? quantization) =>
        LocalModelRef.Create(id, revision, quantization);
}
