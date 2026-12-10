using DataModel;
using Mewdeko.Controllers.Common.RoleRequests;
using Mewdeko.Modules.RoleRequests.Common;
using Mewdeko.Modules.RoleRequests.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mewdeko.Controllers;

/// <summary>
///     Reads and changes a guild's role request settings and keywords for the dashboard.
/// </summary>
[ApiController]
[Route("botapi/[controller]/{guildId}")]
[Authorize("ApiKeyPolicy")]
public class RoleRequestsController(
    RoleRequestService service,
    RoleRequestAi assistant,
    DiscordShardedClient client,
    IDashboardAuditContext auditContext) : Controller
{
    /// <summary>
    ///     Gets the role request settings.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    [HttpGet]
    public async Task<IActionResult> Get(ulong guildId)
    {
        return Ok(ToDto(await service.GetSettingsAsync(guildId), await assistant.IsAvailableAsync(guildId)));
    }

    /// <summary>
    ///     Saves the role request settings.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="request">The settings.</param>
    [HttpPost]
    public async Task<IActionResult> Update(ulong guildId, [FromBody] RoleRequestSettingsDto request)
    {
        var aiAvailable = await assistant.IsAvailableAsync(guildId);
        auditContext.RecordBefore(ToDto(await service.GetSettingsAsync(guildId), aiAvailable));

        var saved = await service.UpdateAsync(guildId, x =>
        {
            x.Enabled = request.Enabled;
            x.UseSelfAssignable = request.UseSelfAssignable;
            x.UseRoleMenus = request.UseRoleMenus;
            x.UseReactionRoles = request.UseReactionRoles;
            x.UseOnboarding = request.UseOnboarding;
            x.ChannelIds = RoleRequestRules.JoinIds(request.ChannelIds);
            x.CooldownSeconds = request.CooldownSeconds;
            x.ChannelCapPerMinute = request.ChannelCapPerMinute;
            x.BackoffThreshold = request.BackoffThreshold;
            x.BackoffWindowSeconds = request.BackoffWindowSeconds;
            x.BackoffSeconds = request.BackoffSeconds;
            x.MinMemberAgeMinutes = request.MinMemberAgeMinutes;
            x.ReplyWhenNotAssignable = request.ReplyWhenNotAssignable;
            x.DeleteAfterSeconds = request.DeleteAfterSeconds;
            x.EmbedTitle = request.EmbedTitle;
            x.EmbedDescription = request.EmbedDescription;
            x.EmbedColor = request.EmbedColor;
            x.IdeaChannelId = request.IdeaChannelId is > 0 ? request.IdeaChannelId : null;
            x.UseAi = request.UseAi;
        });

        var after = ToDto(saved, aiAvailable);
        auditContext.RecordAfter(after);
        return Ok(after);
    }

    /// <summary>
    ///     Lists the roles members can request with their keywords and suggested ones.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="refresh">Whether to read the server's onboarding again.</param>
    [HttpGet("roles")]
    public async Task<IActionResult> Roles(ulong guildId, [FromQuery] bool refresh = false)
    {
        var guild = client.GetGuild(guildId);
        if (guild is null)
            return NotFound("Guild not found.");

        var scope = await service.GetScopeAsync(guild, refresh);
        return Ok(scope.Select(x => new RoleRequestRoleDto
        {
            RoleId = x.RoleId,
            Name = x.Name,
            Position = x.Position,
            Sources = x.Sources.Select(SourceName).ToList(),
            Keywords = [.. x.Keywords],
            Suggestions = [.. x.Suggestions]
        }).ToList());
    }

    /// <summary>
    ///     Replaces the keywords of a role.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="roleId">The role ID.</param>
    /// <param name="request">The keywords.</param>
    [HttpPost("keywords/{roleId}")]
    public async Task<IActionResult> SetKeywords(ulong guildId, ulong roleId,
        [FromBody] RoleRequestKeywordsDto request)
    {
        var guild = client.GetGuild(guildId);
        if (guild?.GetRole(roleId) is null)
            return NotFound("Role not found.");

        auditContext.RecordBefore(new RoleRequestKeywordsDto
        {
            Keywords = (await service.GetKeywordsAsync(guildId)).GetValueOrDefault(roleId) ?? []
        });

        var saved = new RoleRequestKeywordsDto
        {
            Keywords = await service.SetKeywordsAsync(guildId, roleId, request.Keywords)
        };
        auditContext.RecordAfter(saved);
        return Ok(saved);
    }

    private static string SourceName(RoleRequestSource source)
    {
        return source switch
        {
            RoleRequestSource.SelfAssignable => "selfAssignable",
            RoleRequestSource.RoleMenu => "roleMenu",
            RoleRequestSource.ReactionRole => "reactionRole",
            _ => "onboarding"
        };
    }

    private static RoleRequestSettingsDto ToDto(RoleRequestSetting setting, bool aiAvailable)
    {
        return new RoleRequestSettingsDto
        {
            Enabled = setting.Enabled,
            UseSelfAssignable = setting.UseSelfAssignable,
            UseRoleMenus = setting.UseRoleMenus,
            UseReactionRoles = setting.UseReactionRoles,
            UseOnboarding = setting.UseOnboarding,
            ChannelIds = RoleRequestRules.ParseIds(setting.ChannelIds),
            CooldownSeconds = setting.CooldownSeconds,
            ChannelCapPerMinute = setting.ChannelCapPerMinute,
            BackoffThreshold = setting.BackoffThreshold,
            BackoffWindowSeconds = setting.BackoffWindowSeconds,
            BackoffSeconds = setting.BackoffSeconds,
            MinMemberAgeMinutes = setting.MinMemberAgeMinutes,
            ReplyWhenNotAssignable = setting.ReplyWhenNotAssignable,
            DeleteAfterSeconds = setting.DeleteAfterSeconds,
            EmbedTitle = setting.EmbedTitle,
            EmbedDescription = setting.EmbedDescription,
            EmbedColor = setting.EmbedColor,
            IdeaChannelId = setting.IdeaChannelId,
            UseAi = setting.UseAi,
            AiAvailable = aiAvailable
        };
    }
}
