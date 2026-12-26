using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Providers;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>
/// Replays provider answers: the adapter talks to a <see cref="RecordingProviderHandler"/> instead of the network, so each test sees the exact request
/// the adapter built and the answer it parsed. The key is a fixed value the tests search for in requests, responses and errors.
/// </summary>
public sealed class ProviderReplayFixture
{
    public const string ApiKey = "sk-replay-key-7777";

    public ProviderReplayScenario Anthropic() => new(new Uri("https://api.anthropic.com/"), http => new AnthropicProviderAdapter(http));

    public ProviderReplayScenario OpenAi() => new(new Uri("https://api.openai.com/"), http => new OpenAiProviderAdapter(http));

    public ProviderReplayScenario Gemini() => new(new Uri("https://generativelanguage.googleapis.com/"), http => new GeminiProviderAdapter(http));
}

/// <summary>Arranges the replies of one provider adapter and runs one call on it.</summary>
public sealed class ProviderReplayScenario
{
    private readonly RecordingProviderHandler _handler = new();
    private readonly IAiProviderAdapter _adapter;

    public ProviderReplayScenario(Uri baseAddress, Func<HttpClient, IAiProviderAdapter> create)
    {
        _adapter = create(new HttpClient(_handler) { BaseAddress = baseAddress });
    }

    public IReadOnlyList<RecordedRequest> Requests => _handler.Requests;

    public ProviderReplayScenario Replying(int status, string json)
    {
        _handler.Reply(status, json);
        return this;
    }

    public Task<IReadOnlyList<string>> ListModelsAsync() =>
        _adapter.ListModelIdsAsync(ProviderReplayFixture.ApiKey, CancellationToken.None);

    /// <summary>One completion with one declared tool, the way the chat declares the capabilities of a turn.</summary>
    public Task<AiChatResponse> CompleteAsync(string modelId = "model-under-test") =>
        _adapter.CompleteAsync(
            ProviderReplayFixture.ApiKey,
            new AiChatRequest(
                modelId,
                "You are a test assistant.",
                [new AiChatMessage(AiChatRole.User, [new AiTextPart("List my items")])],
                [new AiToolDeclaration("list_items", "Lists the items", new JsonObject { ["type"] = "object" })],
                256),
            CancellationToken.None);

    public Task<AiWebSearchAnswer> SearchWebAsync(string question) =>
        _adapter.SearchWebAsync(ProviderReplayFixture.ApiKey, new AiWebSearchRequest("model-under-test", question, 256, "FR"), CancellationToken.None);

    /// <summary>One completion that sends back the result of a tool call with one JPEG image.</summary>
    public Task<AiChatResponse> CompleteWithToolImageAsync() =>
        _adapter.CompleteAsync(
            ProviderReplayFixture.ApiKey,
            new AiChatRequest(
                "model-under-test",
                "You are a test assistant.",
                [
                    new AiChatMessage(AiChatRole.User, [new AiTextPart("Show me the photo")]),
                    new AiChatMessage(AiChatRole.Assistant, [new AiToolCallPart("call-1", "show_photos", "{}")]),
                    new AiChatMessage(AiChatRole.User, [new AiToolResultPart("call-1", "show_photos", """{"data":1}""") { Images = [AiImage.TryCreate([0xFF, 0xD8, 0xFF, 0xE0])!] }]),
                ],
                [new AiToolDeclaration("show_photos", "Shows the photos", new JsonObject { ["type"] = "object" })],
                256),
            CancellationToken.None);
}

/// <summary>A recorded HTTP request: the method, the path with its query, the headers and the body.</summary>
public sealed record RecordedRequest(string Method, string Path, IReadOnlyDictionary<string, string> Headers, string Body);

/// <summary>Records every request and answers with the queued replies, in order (a default empty object when none is queued).</summary>
public sealed class RecordingProviderHandler : HttpMessageHandler
{
    private readonly Queue<(int Status, string Json)> _replies = new();

    public List<RecordedRequest> Requests { get; } = [];

    public void Reply(int status, string json) => _replies.Enqueue((status, json));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase);
        Requests.Add(new RecordedRequest(request.Method.Method, request.RequestUri!.PathAndQuery.TrimStart('/'), headers, body));

        var (status, json) = _replies.Count > 0 ? _replies.Dequeue() : (200, "{}");
        return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

/// <summary>A provider written by a host, without any change to the package: the extension point of AC-3.3.</summary>
public sealed class HostProviderAdapter : IAiProviderAdapter
{
    public static readonly AiProviderId Id = new("HostModel");

    public AiProviderId Provider => Id;

    public Task<IReadOnlyList<string>> ListModelIdsAsync(string? apiKey, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(["host-model-1"]);

    public Task<AiChatResponse> CompleteAsync(string? apiKey, AiChatRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(new AiChatResponse([new AiTextPart("Answer from the host provider.")], new AiUsage(1, 1)));
}
