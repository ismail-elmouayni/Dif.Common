using System.Net;
using System.Text;
using System.Text.Json;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

/// <summary>
/// A scripted HTTP answer for the ViewModel tests. The real <c>AiHarnessClient</c> runs over it, so the ViewModels are exercised through the same
/// wire as the host. Answers queue per route in order and the last one repeats. An unscripted route answers 404 with a message, so a test that
/// forgets a call fails visibly instead of passing on a default.
/// </summary>
public sealed class AiScriptedHttp : HttpMessageHandler
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<(string Method, string Path), Queue<Scripted>> _routes = [];
    private readonly List<AiRecordedRequest> _requests = [];
    private readonly List<AiRecordedRequest> _cancelled = [];

    public AiScriptedHttp()
    {
        Http = new HttpClient(this) { BaseAddress = new Uri("https://api.test/") };
    }

    /// <summary>The client the harness client runs over.</summary>
    public HttpClient Http { get; }

    /// <summary>Every request the client sent, in order.</summary>
    public IReadOnlyList<AiRecordedRequest> Requests => _requests;

    /// <summary>The held back requests the client gave up before their answer.</summary>
    public IReadOnlyList<AiRecordedRequest> Cancelled => _cancelled;

    /// <summary>Scripts an answer of a route. The body is serialized with the web options of the client; a null body is an empty answer.</summary>
    public AiScriptedHttp Answer(string method, string path, HttpStatusCode status, object? body = null)
    {
        var text = body is null ? string.Empty : JsonSerializer.Serialize(body, _json);
        return Enqueue(method, path, new Scripted(status, text, NoAnswer: false));
    }

    /// <summary>Scripts an answer that is held back until <paramref name="gate"/> completes, so a test can interleave another call before it.</summary>
    public AiScriptedHttp AnswerAfter(string method, string path, HttpStatusCode status, Task gate, object? body = null)
    {
        var text = body is null ? string.Empty : JsonSerializer.Serialize(body, _json);
        return Enqueue(method, path, new Scripted(status, text, NoAnswer: false, Gate: gate));
    }

    /// <summary>Scripts a route where no answer comes back (the network fails before the server replies).</summary>
    public AiScriptedHttp NoAnswer(string method, string path) => Enqueue(method, path, new Scripted(HttpStatusCode.OK, string.Empty, NoAnswer: true));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var sent = new AiRecordedRequest(request.Method.Method, uri.AbsolutePath, uri.Query, body);
        _requests.Add(sent);
        if (!_routes.TryGetValue((request.Method.Method, uri.AbsolutePath), out var queue))
        {
            return Reply(HttpStatusCode.NotFound, JsonSerializer.Serialize(new { message = $"unscripted {request.Method.Method} {uri.AbsolutePath}" }, _json));
        }

        var answer = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        if (answer.Gate is { } gate)
        {
            try
            {
                await gate.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _cancelled.Add(sent);
                throw;
            }
        }

        if (answer.NoAnswer)
        {
            throw new HttpRequestException("The server did not answer.");
        }

        return Reply(answer.Status, answer.Body);
    }

    /// <summary>The requests sent to one route, in order.</summary>
    public IReadOnlyList<AiRecordedRequest> RequestsTo(string method, string path) =>
        _requests.Where(request => request.Method == method && request.Path == path).ToList();

    private AiScriptedHttp Enqueue(string method, string path, Scripted answer)
    {
        if (!_routes.TryGetValue((method, path), out var queue))
        {
            queue = new Queue<Scripted>();
            _routes[(method, path)] = queue;
        }

        queue.Enqueue(answer);
        return this;
    }

    private static HttpResponseMessage Reply(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };

    private sealed record Scripted(HttpStatusCode Status, string Body, bool NoAnswer, Task? Gate = null);
}

/// <summary>One request the client sent: the method, the path, the query string and the body text.</summary>
public sealed record AiRecordedRequest(string Method, string Path, string Query, string? Body);
