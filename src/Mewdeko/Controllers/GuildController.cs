using System.Net.Http;
using Mewdeko.Controllers.Common.Guild;
using Mewdeko.Modules.Administration.Services;
using Microsoft.AspNetCore.Mvc;

namespace Mewdeko.Controllers;

/// <summary>
///     Controller for guild/server information endpoints
/// </summary>
[ApiController]
[Route("botapi/[controller]")]
public class GuildController : ControllerBase
{
    private readonly AdministrationService adminService;
    private readonly DiscordShardedClient client;
    private readonly ILogger<GuildController> logger;
    private readonly IDashboardAuditContext auditContext;

    /// <summary>
    ///     Initializes a new instance of the GuildController class
    /// </summary>
    /// <param name="client">The Discord sharded client</param>
    /// <param name="logger">The logger instance</param>
    /// <param name="adminService">The administration service</param>
    /// <param name="auditContext">Records before/after state for the dashboard audit log.</param>
    public GuildController(DiscordShardedClient client, ILogger<GuildController> logger,
        AdministrationService adminService, IDashboardAuditContext auditContext)
    {
        this.client = client;
        this.logger = logger;
        this.adminService = adminService;
        this.auditContext = auditContext;
    }

    /// <summary>
    ///     Gets essential guild information for dashboard display
    /// </summary>
    /// <param name="guildId">The guild ID</param>
    /// <returns>Guild information for dashboard theming and display</returns>
    [HttpGet("{guildId}/info")]
    public IActionResult GetGuildInfo(ulong guildId)
    {
        try
        {
            var guild = client.GetGuild(guildId);
            if (guild == null)
                return NotFound($"Guild with ID {guildId} not found");

            var guildInfo = new GuildInfoModel
            {
                Id = guild.Id,
                Name = guild.Name,
                Icon = guild.IconId,
                IconUrl =
                    guild.IconId != null
                        ? $"https://cdn.discordapp.com/icons/{guild.Id}/{guild.IconId}.{(guild.IconId.StartsWith("a_") ? "gif" : "png")}"
                        : null,
                Banner = guild.BannerId,
                BannerUrl =
                    guild.BannerId != null
                        ? $"https://cdn.discordapp.com/banners/{guild.Id}/{guild.BannerId}.{(guild.BannerId.StartsWith("a_") ? "gif" : "png")}?size=1024"
                        : null,
                SplashUrl =
                    guild.SplashId != null
                        ? $"https://cdn.discordapp.com/splashes/{guild.Id}/{guild.SplashId}.png?size=1024"
                        : null,
                DiscoverySplashUrl =
                    guild.DiscoverySplashId != null
                        ? $"https://cdn.discordapp.com/discovery-splashes/{guild.Id}/{guild.DiscoverySplashId}.png?size=1024"
                        : null,
                Description = guild.Description,
                MemberCount = guild.MemberCount,
                PremiumTier = (int)guild.PremiumTier,
                OwnerId = guild.OwnerId,
                CreatedAt = guild.CreatedAt
            };

            return Ok(guildInfo);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving guild info for {GuildId}", guildId);
            return StatusCode(500, "Internal server error");
        }
    }

    /// <summary>
    ///     Gets the bot's guild-specific profile (avatar, banner, bio)
    /// </summary>
    /// <param name="guildId">The guild ID</param>
    /// <returns>Bot's guild profile information</returns>
    [HttpGet("{guildId}/bot-profile")]
    public async Task<IActionResult> GetBotGuildProfile(ulong guildId)
    {
        try
        {
            var guild = client.GetGuild(guildId);
            if (guild == null)
                return NotFound($"Guild with ID {guildId} not found");

            var profileData = await adminService.GetGuildProfile(guildId);

            var response = new BotGuildProfileResponse
            {
                Avatar = profileData.TryGetValue("avatar", out var avatar) ? avatar?.ToString() : null,
                Banner = profileData.TryGetValue("banner", out var banner) ? banner?.ToString() : null,
                Bio = profileData.TryGetValue("bio", out var bio) ? bio?.ToString() : null,
                Nickname = profileData.TryGetValue("nick", out var nick) ? nick?.ToString() : null
            };

            // Avatar and Banner are stored as full URLs in DB, just pass them through
            response.AvatarUrl = response.Avatar;
            response.BannerUrl = response.Banner;

            return Ok(response);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving bot guild profile for {GuildId}", guildId);
            return StatusCode(500, "Internal server error");
        }
    }

    /// <summary>
    ///     Sets the bot's guild-specific profile (avatar, banner, bio)
    /// </summary>
    /// <param name="guildId">The guild ID</param>
    /// <param name="request">Profile update request</param>
    /// <returns>Success status</returns>
    [HttpPost("{guildId}/bot-profile")]
    public async Task<IActionResult> SetBotGuildProfile(ulong guildId, [FromBody] SetGuildProfileRequest request)
    {
        try
        {
            var guild = client.GetGuild(guildId);
            if (guild == null)
                return NotFound($"Guild with ID {guildId} not found");

            // Validate at least one field is provided
            if (string.IsNullOrWhiteSpace(request.AvatarUrl) &&
                string.IsNullOrWhiteSpace(request.BannerUrl) &&
                string.IsNullOrWhiteSpace(request.Bio))
            {
                return BadRequest("At least one field (AvatarUrl, BannerUrl, or Bio) must be provided");
            }

            auditContext.RecordBefore(await adminService.GetGuildProfile(guildId));
            await adminService.SetGuildProfile(guildId, request.AvatarUrl, request.BannerUrl, request.Bio);
            auditContext.RecordAfter(await adminService.GetGuildProfile(guildId));

            return Ok(new
            {
                success = true, message = "Guild profile updated successfully"
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is >= System.Net.HttpStatusCode.BadRequest
                                                  and < System.Net.HttpStatusCode.InternalServerError)
        {
            logger.LogWarning("Discord rejected the bot profile update for {GuildId}: {Message}", guildId,
                ex.Message);
            return BadRequest(ex.Message);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "HTTP error setting bot guild profile for {GuildId}", guildId);
            return StatusCode(502, "Failed to communicate with Discord API");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error setting bot guild profile for {GuildId}", guildId);
            return StatusCode(500, "Internal server error");
        }
    }

    /// <summary>
    ///     Resets parts of the bot's guild-specific profile so the bot shows its global avatar, banner or bio
    ///     in this guild again. Every part is reset when none is named.
    /// </summary>
    /// <param name="guildId">The guild ID</param>
    /// <param name="avatar">Whether to reset the avatar</param>
    /// <param name="banner">Whether to reset the banner</param>
    /// <param name="bio">Whether to reset the bio</param>
    /// <returns>Success status</returns>
    [HttpDelete("{guildId}/bot-profile")]
    public async Task<IActionResult> ResetBotGuildProfile(ulong guildId, [FromQuery] bool avatar = true,
        [FromQuery] bool banner = true, [FromQuery] bool bio = true)
    {
        try
        {
            var guild = client.GetGuild(guildId);
            if (guild == null)
                return NotFound($"Guild with ID {guildId} not found");

            if (!avatar && !banner && !bio)
                return BadRequest("At least one of avatar, banner or bio must be reset");

            auditContext.RecordBefore(await adminService.GetGuildProfile(guildId));
            await adminService.ResetGuildProfile(guildId, avatar, banner, bio);
            auditContext.RecordAfter(await adminService.GetGuildProfile(guildId));

            return Ok(new
            {
                success = true, message = "Guild profile reset successfully"
            });
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "HTTP error resetting bot guild profile for {GuildId}", guildId);
            return StatusCode(502, "Failed to communicate with Discord API");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error resetting bot guild profile for {GuildId}", guildId);
            return StatusCode(500, "Internal server error");
        }
    }
}