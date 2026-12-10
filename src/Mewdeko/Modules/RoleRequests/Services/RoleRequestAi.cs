using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using Mewdeko.Modules.RoleRequests.Common;
using Mewdeko.Modules.Utility.Services;
using Mewdeko.Modules.Utility.Services.Impl;

namespace Mewdeko.Modules.RoleRequests.Services;

/// <summary>
///     Asks the server's Anthropic model which roles a member's message is about.
/// </summary>
public class RoleRequestAi : INService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly AiService ai;
    private readonly ClaudeClient claude;
    private readonly ILogger<RoleRequestAi> logger;
    private readonly AiPrivacyService privacy;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RoleRequestAi" /> class.
    /// </summary>
    /// <param name="ai">The AI chat service, which holds each server's key and model.</param>
    /// <param name="privacy">Each member's choice about AI lookups.</param>
    /// <param name="httpClientFactory">The HTTP client factory.</param>
    /// <param name="logger">The logger instance.</param>
    public RoleRequestAi(AiService ai, AiPrivacyService privacy, IHttpClientFactory httpClientFactory,
        ILogger<RoleRequestAi> logger)
    {
        this.ai = ai;
        this.privacy = privacy;
        this.logger = logger;
        claude = new ClaudeClient(httpClientFactory);
    }

    /// <summary>
    ///     Whether a server has an Anthropic key and model saved in its AI chat settings.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <returns>True when role requests can use the assistant.</returns>
    public async Task<bool> IsAvailableAsync(ulong guildId)
    {
        var config = await ai.GetOrCreateConfig(guildId);
        return config.Provider == (int)AiService.AiProvider.Claude && !string.IsNullOrWhiteSpace(config.ApiKey) &&
               !string.IsNullOrWhiteSpace(config.Model);
    }

    /// <summary>
    ///     Asks which of a server's requestable roles a message is about.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="roles">The roles members can give themselves.</param>
    /// <param name="message">The member's message.</param>
    /// <param name="authorId">The member who wrote the message.</param>
    /// <returns>
    ///     The roles picked, or none when the assistant is not set up, fails, finds nothing or the member opted out
    ///     of AI lookups.
    /// </returns>
    public async Task<IReadOnlyList<ulong>> PickAsync(ulong guildId, IReadOnlyList<RoleRequestAiRole> roles,
        string message, ulong authorId)
    {
        if (roles.Count == 0 || await privacy.IsOptedOutAsync(authorId))
            return [];

        var config = await ai.GetOrCreateConfig(guildId);
        if (config.Provider != (int)AiService.AiProvider.Claude || string.IsNullOrWhiteSpace(config.ApiKey) ||
            string.IsNullOrWhiteSpace(config.Model))
            return [];

        try
        {
            using var cancel = new CancellationTokenSource(Timeout);
            var messages = new JsonArray
            {
                new JsonObject
                {
                    ["role"] = "user", ["content"] = RoleRequestAiText.Question(roles, message)
                }
            };

            var turn = new ClaudeTurn();
            var answer = new StringBuilder();
            var events = await claude.StreamTurnAsync(config.Model, config.ApiKey, RoleRequestAiText.System, messages,
                new JsonArray(), cancel.Token);
            await foreach (var json in events.WithCancellation(cancel.Token))
                answer.Append(turn.Read(json).Text);

            return RoleRequestAiText.Picks(answer.ToString(), roles);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Role request assistant failed in {GuildId}", guildId);
            return [];
        }
    }
}
