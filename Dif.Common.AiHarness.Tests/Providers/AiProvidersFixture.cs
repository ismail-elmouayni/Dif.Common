using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Providers;
using Dif.Common.AiHarness.Simulation;
using Microsoft.Extensions.Hosting;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>Owns the provider scenarios: the model filters, the simulated adapter and the endpoint validator. Test classes only call one scenario.</summary>
public sealed class AiProvidersFixture
{
    public static bool OpenAiKeeps(string modelId) => OpenAiModelFilter.IsChatCapable(modelId);

    public static bool GeminiKeeps(string modelId) => GeminiModelFilter.IsChatCapable(modelId);

    public static async Task<AiChatResponse> SimulatedCompletion(string? apiKey, bool withPingTool)
    {
        var store = new ScriptedAiProviderStore();
        var adapter = new ScriptedAiProviderAdapter(AiProviderId.Anthropic, store);
        var tools = withPingTool
            ? new List<AiToolDeclaration> { new("ping", "Probe", new System.Text.Json.Nodes.JsonObject()) }
            : new List<AiToolDeclaration>();
        var request = new AiChatRequest("model", string.Empty, [new AiChatMessage(AiChatRole.User, [new AiTextPart("hi")])], tools, 16);
        return await adapter.CompleteAsync(apiKey, request, CancellationToken.None);
    }

    public static async Task<AiProviderErrorKind?> SimulatedFailureKind(string apiKey)
    {
        var adapter = new ScriptedAiProviderAdapter(AiProviderId.OpenAI, new ScriptedAiProviderStore());
        var request = new AiChatRequest("model", string.Empty, [new AiChatMessage(AiChatRole.User, [new AiTextPart("hi")])], [], 16);
        try
        {
            await adapter.CompleteAsync(apiKey, request, CancellationToken.None);
            return null;
        }
        catch (AiProviderException exception)
        {
            return exception.Kind;
        }
    }

    public static IReadOnlyList<string> EndpointProblems(bool production, string anthropicUrl)
    {
        var validator = new AiProvidersOptionsValidator(new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = production ? Environments.Production : Environments.Development });
        var options = new AiProvidersOptions { Anthropic = new AiProviderEndpointOptions { BaseUrl = anthropicUrl } };
        var result = validator.Validate(null, options);
        return result.Failed ? result.Failures.ToList() : [];
    }
}
