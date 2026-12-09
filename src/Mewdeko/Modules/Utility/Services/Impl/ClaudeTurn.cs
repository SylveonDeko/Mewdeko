using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mewdeko.Modules.Utility.Services.Impl;

/// <summary>
///     A tool call made by Claude.
/// </summary>
/// <param name="Id">The call ID a result is matched to.</param>
/// <param name="Name">The tool name.</param>
/// <param name="Input">The arguments.</param>
public record ClaudeToolCall(string Id, string Name, JsonObject Input);

/// <summary>
///     What one stream event added to a response.
/// </summary>
/// <param name="Text">Answer text, when the event carried any.</param>
/// <param name="ToolStarted">Whether the event opened a tool call.</param>
public readonly record struct ClaudeTurnEvent(string? Text, bool ToolStarted);

/// <summary>
///     Collects one streamed Claude response.
/// </summary>
public class ClaudeTurn
{
    private readonly SortedDictionary<int, JsonObject> blocks = new();
    private readonly Dictionary<int, StringBuilder> toolInputs = new();

    /// <summary>
    ///     Why the response ended, once the stream has said so.
    /// </summary>
    public string? StopReason { get; private set; }

    /// <summary>
    ///     Tokens read by the model for this response.
    /// </summary>
    public int InputTokens { get; private set; }

    /// <summary>
    ///     Tokens written by the model for this response.
    /// </summary>
    public int OutputTokens { get; private set; }

    /// <summary>
    ///     Whether the stream has delivered its last event.
    /// </summary>
    public bool Finished { get; private set; }

    /// <summary>
    ///     The calls to tools the bot runs itself.
    /// </summary>
    public IReadOnlyList<ClaudeToolCall> ToolCalls => Calls("tool_use");

    /// <summary>
    ///     The calls to tools Anthropic runs, such as web search.
    /// </summary>
    public IReadOnlyList<ClaudeToolCall> ServerToolCalls => Calls("server_tool_use");

    /// <summary>
    ///     Reads one stream event and reports what it added.
    /// </summary>
    /// <param name="json">The event data.</param>
    public ClaudeTurnEvent Read(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject root)
            return default;

        switch ((string?)root["type"])
        {
            case "message_start":
                ReadUsage(root["message"]?["usage"]);
                return default;
            case "content_block_start":
                return StartBlock(root);
            case "content_block_delta":
                return new ClaudeTurnEvent(ApplyDelta(root), false);
            case "content_block_stop":
                CloseBlock((int?)root["index"] ?? -1);
                return default;
            case "message_delta":
                StopReason = (string?)root["delta"]?["stop_reason"] ?? StopReason;
                ReadUsage(root["usage"]);
                return default;
            case "message_stop":
                Finished = true;
                return default;
            case "error":
                throw new InvalidOperationException((string?)root["error"]?["message"] ??
                                                    "The model returned an error.");
            default:
                return default;
        }
    }

    /// <summary>
    ///     Builds the assistant message that hands this response back to Claude on the next request.
    /// </summary>
    public JsonObject ToAssistantMessage()
    {
        var content = new JsonArray();
        foreach (var block in blocks.Values)
        {
            if ((string?)block["type"] == "text" && string.IsNullOrWhiteSpace((string?)block["text"]))
                continue;
            content.Add(block.DeepClone());
        }

        return new JsonObject
        {
            ["role"] = "assistant", ["content"] = content
        };
    }

    private IReadOnlyList<ClaudeToolCall> Calls(string blockType)
    {
        return blocks.Values
            .Where(block => (string?)block["type"] == blockType)
            .Select(block => new ClaudeToolCall((string?)block["id"] ?? "", (string?)block["name"] ?? "",
                block["input"] as JsonObject ?? new JsonObject()))
            .ToList();
    }

    private ClaudeTurnEvent StartBlock(JsonObject root)
    {
        if (root["content_block"]?.DeepClone() is not JsonObject block)
            return default;

        var index = (int?)root["index"] ?? blocks.Count;
        blocks[index] = block;
        if ((string?)block["type"] is not ("tool_use" or "server_tool_use"))
            return default;

        toolInputs[index] = new StringBuilder();
        return new ClaudeTurnEvent(null, true);
    }

    private string? ApplyDelta(JsonObject root)
    {
        var index = (int?)root["index"] ?? -1;
        if (!blocks.TryGetValue(index, out var block) || root["delta"] is not JsonObject delta)
            return null;

        switch ((string?)delta["type"])
        {
            case "text_delta":
                var text = (string?)delta["text"] ?? "";
                block["text"] = (string?)block["text"] + text;
                return text;
            case "input_json_delta":
                if (toolInputs.TryGetValue(index, out var input))
                    input.Append((string?)delta["partial_json"]);
                return null;
            case "thinking_delta":
                block["thinking"] = (string?)block["thinking"] + (string?)delta["thinking"];
                return null;
            case "signature_delta":
                block["signature"] = (string?)block["signature"] + (string?)delta["signature"];
                return null;
            case "citations_delta":
                if (block["citations"] is not JsonArray citations)
                {
                    citations = new JsonArray();
                    block["citations"] = citations;
                }

                if (delta["citation"]?.DeepClone() is { } citation)
                    citations.Add(citation);
                return null;
            default:
                return null;
        }
    }

    private void CloseBlock(int index)
    {
        if (!toolInputs.Remove(index, out var input) || !blocks.TryGetValue(index, out var block))
            return;

        block["input"] = ParseInput(input.ToString());
    }

    private static JsonObject ParseInput(string json)
    {
        if (json.Length == 0)
            return new JsonObject();

        try
        {
            return JsonNode.Parse(json) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    private void ReadUsage(JsonNode? usage)
    {
        if (usage is not JsonObject values)
            return;

        if ((int?)values["input_tokens"] is { } input)
            InputTokens = input;
        if ((int?)values["output_tokens"] is { } output)
            OutputTokens = output;
    }
}
