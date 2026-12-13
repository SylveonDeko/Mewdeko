using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using DataModel;
using Serilog;

namespace Mewdeko.Modules.Utility.Services.Impl;

/// <summary>
///     Implements Claude AI functionality using direct API calls to Anthropic's API.
/// </summary>
public class ClaudeClient : IAiClient
{
    private const int MaxOutputTokens = 4096;
    private const string MessagesUrl = "https://api.anthropic.com/v1/messages";

    private readonly IHttpClientFactory httpClientFactory;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ClaudeClient" /> class.
    /// </summary>
    /// <param name="httpClientFactory">The HTTP client factory.</param>
    public ClaudeClient(IHttpClientFactory httpClientFactory)
    {
        this.httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    /// <summary>
    ///     Gets the AI provider type for this client.
    /// </summary>
    public AiService.AiProvider Provider => AiService.AiProvider.Claude;

    /// <summary>
    ///     Streams a response from the Claude AI model.
    /// </summary>
    /// <param name="messages">The conversation history.</param>
    /// <param name="model">The model identifier to use.</param>
    /// <param name="apiKey">The API key for authentication.</param>
    /// <param name="cancellationToken">Optional token to cancel the operation.</param>
    /// <returns>A stream containing the raw JSON responses from the Claude API.</returns>
    public Task<IAsyncEnumerable<string>> StreamResponseAsync(IEnumerable<AiMessage> messages, string model,
        string apiKey, CancellationToken cancellationToken = default)
    {
        var history = messages.ToList();
        return StreamTurnAsync(model, apiKey, SystemPrompt(history), ToRequestMessages(history), new JsonArray(),
            cancellationToken);
    }

    /// <summary>
    ///     Streams one response for a conversation that may hold tool calls and tool results.
    /// </summary>
    /// <param name="model">The model identifier to use.</param>
    /// <param name="apiKey">The API key for authentication.</param>
    /// <param name="system">The system prompt, if any.</param>
    /// <param name="messages">The conversation in Messages API form.</param>
    /// <param name="tools">The tools Claude may call.</param>
    /// <param name="cancellationToken">Optional token to cancel the operation.</param>
    /// <returns>The data of each stream event.</returns>
    public async Task<IAsyncEnumerable<string>> StreamTurnAsync(string model, string apiKey, string? system,
        JsonArray messages, JsonArray tools, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = MaxOutputTokens,
            ["messages"] = messages.DeepClone(),
            ["stream"] = true
        };

        if (!string.IsNullOrWhiteSpace(system))
            body["system"] = system;
        if (tools.Count > 0)
            body["tools"] = tools.DeepClone();

        var request = new HttpRequestMessage(HttpMethod.Post, MessagesUrl)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        var response = await httpClientFactory.CreateClient()
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (response.IsSuccessStatusCode)
            return ReadEventsAsync(response, cancellationToken);

        using (response)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Log.Error("Claude API error {Status}: {Error}", response.StatusCode, error);
            throw new HttpRequestException(ErrorMessage(error) ?? $"Claude answered {(int)response.StatusCode}.");
        }
    }

    /// <summary>
    ///     Gets the system prompt stored in a conversation history.
    /// </summary>
    /// <param name="messages">The conversation history.</param>
    public static string? SystemPrompt(IEnumerable<AiMessage> messages)
    {
        return messages.FirstOrDefault(m => m.Role == "system")?.Content;
    }

    /// <summary>
    ///     Converts a stored conversation history to Messages API form.
    /// </summary>
    /// <param name="messages">The conversation history.</param>
    public static JsonArray ToRequestMessages(IEnumerable<AiMessage> messages)
    {
        var result = new JsonArray();
        foreach (var message in messages.Where(m => m.Role != "system" && !string.IsNullOrWhiteSpace(m.Content)))
            result.Add(new JsonObject
            {
                ["role"] = message.Role, ["content"] = message.Content
            });
        return result;
    }

    /// <summary>
    ///     Adds images to the newest message of a request.
    /// </summary>
    /// <param name="messages">The request messages.</param>
    /// <param name="imageUrls">The addresses of the images.</param>
    public static void AttachImages(JsonArray messages, IReadOnlyList<string> imageUrls)
    {
        if (imageUrls.Count == 0 || messages.Count == 0 || messages[^1] is not JsonObject last ||
            last["content"] is not JsonValue text)
            return;

        var content = new JsonArray();
        foreach (var url in imageUrls)
            content.Add(new JsonObject
            {
                ["type"] = "image", ["source"] = new JsonObject
                {
                    ["type"] = "url", ["url"] = url
                }
            });
        content.Add(new JsonObject
        {
            ["type"] = "text", ["text"] = text.GetValue<string>()
        });
        last["content"] = content;
    }

    /// <summary>
    ///     Builds the user message that answers the tool calls of a response.
    /// </summary>
    /// <param name="results">Each call ID with its result text and whether the call failed.</param>
    public static JsonObject ToolResultMessage(IEnumerable<(string CallId, string Content, bool IsError)> results)
    {
        var content = new JsonArray();
        foreach (var (callId, text, isError) in results)
            content.Add(new JsonObject
            {
                ["type"] = "tool_result", ["tool_use_id"] = callId, ["content"] = text, ["is_error"] = isError
            });

        return new JsonObject
        {
            ["role"] = "user", ["content"] = content
        };
    }

    private static async IAsyncEnumerable<string> ReadEventsAsync(HttpResponseMessage response,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using (response)
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (line.StartsWith("data: ", StringComparison.Ordinal))
                    yield return line["data: ".Length..];
            }
        }
    }

    private static string? ErrorMessage(string body)
    {
        try
        {
            return (string?)JsonNode.Parse(body)?["error"]?["message"];
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
