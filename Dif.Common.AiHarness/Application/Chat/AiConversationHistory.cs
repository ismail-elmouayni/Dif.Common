using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Chat;

/// <summary>
/// Turns the stored messages of one conversation into the neutral history of the next request. Only the conversation's own messages are used, so no
/// other conversation, user or tenant can reach the model. Tool calls and results are grouped into the shape the providers require. The history is
/// trimmed by whole turns: a turn starts at a user message, so the trimmed history starts with a user message and never splits a call from its result.
/// </summary>
public static class AiConversationHistory
{
    private const string _refused = "refused";
    private const string _failed = "failed";

    public static IReadOnlyList<AiChatMessage> Build(IReadOnlyList<AiMessage> messages, int maxMessages, AiTurnImages? images = null)
    {
        var turnImages = images ?? AiTurnImages.None;
        var relevant = messages
            .Where(message => message.Kind is AiMessageKind.User or AiMessageKind.Assistant or AiMessageKind.ToolCall or AiMessageKind.ToolResult)
            .ToList();
        var callNames = relevant
            .Where(message => message.Kind == AiMessageKind.ToolCall && message.ToolCallId is not null)
            .GroupBy(message => message.ToolCallId!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => ReadCall(group.First().Content).Name, StringComparer.Ordinal);

        var history = new List<AiChatMessage>();
        foreach (var message in Trim(relevant, maxMessages))
        {
            switch (message.Kind)
            {
                case AiMessageKind.User:
                    history.Add(new AiChatMessage(AiChatRole.User, [new AiTextPart(message.Content)]));
                    break;
                case AiMessageKind.Assistant:
                    history.Add(new AiChatMessage(AiChatRole.Assistant, [new AiTextPart(message.Content)]));
                    break;
                case AiMessageKind.ToolCall:
                    var (name, arguments) = ReadCall(message.Content);
                    Append(history, AiChatRole.Assistant, new AiToolCallPart(message.ToolCallId ?? string.Empty, name, arguments, message.ProviderMetadata));
                    break;
                case AiMessageKind.ToolResult:
                    var resultName = message.ToolCallId is not null && callNames.TryGetValue(message.ToolCallId, out var known)
                        ? known
                        : ReadCapability(message.Content);
                    Append(history, AiChatRole.User, turnImages.ToPart(message.ToolCallId ?? string.Empty, resultName, message.Content, ParseOrNull(message.Content), IsError(message.Content)));
                    break;
            }
        }

        return history;
    }

    /// <summary>Keeps the newest whole turns that fit the limit. Messages before the first user message are dropped.</summary>
    private static List<AiMessage> Trim(IReadOnlyList<AiMessage> relevant, int maxMessages)
    {
        var turns = new List<List<AiMessage>>();
        foreach (var message in relevant)
        {
            if (message.Kind == AiMessageKind.User)
            {
                turns.Add([message]);
            }
            else if (turns.Count > 0)
            {
                turns[^1].Add(message);
            }
        }

        var kept = new List<AiMessage>();
        var count = 0;
        for (var index = turns.Count - 1; index >= 0; index--)
        {
            // The newest turn is always kept, even when it alone exceeds the limit: a turn is never cut in two.
            if (kept.Count > 0 && count + turns[index].Count > maxMessages)
            {
                break;
            }

            kept.InsertRange(0, turns[index]);
            count += turns[index].Count;
        }

        return kept;
    }

    /// <summary>Adds a tool part to the last message of the same role when that message holds only tool parts, as one provider turn.</summary>
    private static void Append(List<AiChatMessage> history, AiChatRole role, AiPart part)
    {
        if (history.Count > 0 && history[^1].Role == role && history[^1].Parts.All(item => item is AiToolCallPart or AiToolResultPart))
        {
            history[^1] = history[^1] with { Parts = [.. history[^1].Parts, part] };
            return;
        }

        history.Add(new AiChatMessage(role, [part]));
    }

    /// <summary>The stored call content is <c>{"capability": name, "arguments": {...}}</c>.</summary>
    private static (string Name, string Arguments) ReadCall(string content)
    {
        var node = ParseOrNull(content) as JsonObject;
        var name = node?["capability"]?.GetValue<string>() ?? "unknown";
        var arguments = node?["arguments"]?.ToJsonString() ?? "{}";
        return (name, arguments);
    }

    private static string ReadCapability(string envelope) =>
        ParseOrNull(envelope) is JsonObject node && node["capability"]?.GetValue<string>() is { } name ? name : "unknown";

    /// <summary>A refused or failed result carries its status at the top level.</summary>
    private static bool IsError(string envelope) =>
        ParseOrNull(envelope) is JsonObject node
        && node["status"]?.GetValue<string>() is { } status
        && status is _refused or _failed;

    private static JsonNode? ParseOrNull(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
