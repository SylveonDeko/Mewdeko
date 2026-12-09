using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using DataModel;
using LinqToDB;
using LinqToDB.Async;
using Mewdeko.Modules.Minecraft.Services;

namespace Mewdeko.Modules.Administration.Services;

/// <summary>
///     Service for managing reaction-based role assignments and removals.
/// </summary>
public class RoleCommandsService : INService
{
    private readonly IDataConnectionFactory dbFactory;
    private readonly GuildSettingsService guildSettings;
    private readonly ILogger<RoleCommandsService> logger;

    /// <summary>
    ///     The HTTP client that downloads role icons. It only connects to public addresses, which also holds
    ///     for every redirect it follows.
    /// </summary>
    private static readonly HttpClient IconHttp = new(new SocketsHttpHandler
    {
        ConnectCallback = ConnectToPublicHostAsync,
        MaxAutomaticRedirections = 3,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    /// <summary>
    ///     The largest role icon image Discord accepts, in bytes.
    /// </summary>
    private const int MaxRoleIconBytes = 256 * 1024;


    /// <summary>
    ///     Initializes a new instance of the RoleCommandsService.
    /// </summary>
    /// <param name="dbFactory">Provider for database context access.</param>
    /// <param name="eventHandler">Event handler for Discord events.</param>
    /// <param name="guildSettings">Service for accessing guild configurations.</param>
    /// <param name="logger">The logger instance for structured logging.</param>
    public RoleCommandsService(
        IDataConnectionFactory dbFactory,
        EventHandler eventHandler,
        GuildSettingsService guildSettings, ILogger<RoleCommandsService> logger)
    {
        this.dbFactory = dbFactory;
        this.guildSettings = guildSettings;
        this.logger = logger;

        eventHandler.Subscribe("ReactionAdded", "RoleCommandsService", HandleReactionAdded);
        eventHandler.Subscribe("ReactionRemoved", "RoleCommandsService", HandleReactionRemoved);
    }

    /// <summary>
    ///     Handles when a reaction is added to a message.
    /// </summary>
    private async Task HandleReactionAdded(
        Cacheable<IUserMessage, ulong> msg,
        Cacheable<IMessageChannel, ulong> chan,
        SocketReaction reaction)
    {
        try
        {
            if (!reaction.User.IsSpecified || reaction.User.Value.IsBot ||
                reaction.User.Value is not SocketGuildUser gusr)
                return;

            if (chan.Value is not SocketGuildChannel gch)
                return;

            var reactRoles = await guildSettings.GetReactionRoles(gch.Guild.Id);
            if (reactRoles == null || reactRoles.Count == 0)
                return;

            var conf = reactRoles.FirstOrDefault(x => x.MessageId == msg.Id);

            var reactionRole = conf?.ReactionRoles.FirstOrDefault(x =>
                x.EmoteName == reaction.Emote.Name || x.EmoteName == reaction.Emote.ToString());
            if (reactionRole == null)
                return;

            if (conf.Exclusive)
            {
                await HandleExclusiveRole(gusr, msg, conf, reactionRole, reaction).ConfigureAwait(false);
            }

            var toAdd = gusr.Guild.GetRole(reactionRole.RoleId);
            if (toAdd != null && gusr.Roles.All(r => r.Id != toAdd.Id))
                await gusr.AddRolesAsync([toAdd]).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var gch = chan.Value as IGuildChannel;
            logger.LogError(ex, "Reaction Role Add failed in Guild {GuildId}", gch?.GuildId);
        }
    }

    /// <summary>
    ///     Gives a member the role of a reaction role, the way reacting would. On an exclusive message the member's
    ///     other roles from that message are taken first.
    /// </summary>
    /// <param name="user">The member.</param>
    /// <param name="conf">The reaction role message.</param>
    /// <param name="reactionRole">The reaction role to give.</param>
    /// <returns>Whether the role was given.</returns>
    public async Task<bool> GrantReactionRoleAsync(SocketGuildUser user, ReactionRoleMessage conf,
        ReactionRole reactionRole)
    {
        var role = user.Guild.GetRole(reactionRole.RoleId);
        if (role is null)
            return false;

        if (conf.Exclusive)
            await RemoveExclusiveSiblingsAsync(user, conf, reactionRole).ConfigureAwait(false);

        if (user.Roles.Any(r => r.Id == role.Id))
            return true;

        try
        {
            await user.AddRoleAsync(role).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not give reaction role {RoleId} to {UserId}", role.Id, user.Id);
            return false;
        }
    }

    /// <summary>
    ///     Takes a reaction role from a member, the way removing the reaction would. Exclusive messages keep their
    ///     roles when a reaction is removed, so nothing is taken from them.
    /// </summary>
    /// <param name="user">The member.</param>
    /// <param name="conf">The reaction role message.</param>
    /// <param name="reactionRole">The reaction role to take.</param>
    /// <returns>Whether the role was taken.</returns>
    public async Task<bool> RemoveReactionRoleAsync(SocketGuildUser user, ReactionRoleMessage conf,
        ReactionRole reactionRole)
    {
        var role = user.Guild.GetRole(reactionRole.RoleId);
        if (role is null || conf.Exclusive)
            return false;

        if (user.Roles.All(r => r.Id != role.Id))
            return true;

        try
        {
            await user.RemoveRoleAsync(role).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not remove reaction role {RoleId} from {UserId}", role.Id, user.Id);
            return false;
        }
    }

    private async Task RemoveExclusiveSiblingsAsync(SocketGuildUser user, ReactionRoleMessage conf,
        ReactionRole currentRole)
    {
        var roleIdsToRemove = conf.ReactionRoles
            .Where(x => x.RoleId != currentRole.RoleId)
            .Select(x => user.Guild.GetRole(x.RoleId))
            .Where(x => x != null && user.Roles.Any(ur => ur.Id == x.Id))
            .ToList();

        if (roleIdsToRemove.Any())
        {
            try
            {
                await user.RemoveRolesAsync(roleIdsToRemove).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Error removing exclusive roles from user {UserId}", user.Id);
            }
        }
    }

    private async Task HandleExclusiveRole(
        SocketGuildUser user,
        Cacheable<IUserMessage, ulong> msg,
        ReactionRoleMessage conf,
        ReactionRole currentRole,
        SocketReaction reaction)
    {
        await RemoveExclusiveSiblingsAsync(user, conf, currentRole).ConfigureAwait(false);

        try
        {
            var message = await msg.GetOrDownloadAsync().ConfigureAwait(false);
            foreach (var (key, _) in message.Reactions)
            {
                if (key.Name == reaction.Emote.Name)
                    continue;

                var reactedUsers = await message.GetReactionUsersAsync(key, 10).FlattenAsync();
                if (reactedUsers.Any(u => u.Id == user.Id))
                {
                    try
                    {
                        await message.RemoveReactionAsync(key, user).ConfigureAwait(false);
                        await Task.Delay(100);
                    }
                    catch
                    {
                        /* ignored */
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error removing other reactions for exclusive role for user {UserId}", user.Id);
        }
    }

    /// <summary>
    ///     Handles when a reaction is removed from a message.
    /// </summary>
    private async Task HandleReactionRemoved(
        Cacheable<IUserMessage, ulong> msg,
        Cacheable<IMessageChannel, ulong> chan,
        SocketReaction reaction)
    {
        try
        {
            if (!reaction.User.IsSpecified || reaction.User.Value.IsBot ||
                reaction.User.Value is not SocketGuildUser gusr)
                return;

            if (chan.Value is not SocketGuildChannel gch)
                return;

            var reactRoles = await guildSettings.GetReactionRoles(gch.Guild.Id);
            if (reactRoles == null || reactRoles.Count == 0)
                return;

            var conf = reactRoles.FirstOrDefault(x => x.MessageId == msg.Id);
            if (conf == null) return;

            if (conf.Exclusive)
                return;

            var reactionRole = conf.ReactionRoles.FirstOrDefault(x =>
                x.EmoteName == reaction.Emote.Name || x.EmoteName == reaction.Emote.ToString());
            if (reactionRole == null)
                return;

            var toRemove = gusr.Guild.GetRole(reactionRole.RoleId);
            if (toRemove != null && gusr.Roles.Any(r => r.Id == toRemove.Id))
                await gusr.RemoveRolesAsync([toRemove]).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var gch = chan.Value as IGuildChannel;
            logger.LogError(ex, "Reaction Role Remove failed in Guild {GuildId}", gch?.GuildId);
        }
    }

    /// <summary>
    ///     Gets all reaction role messages for a guild, ordered by Index.
    /// </summary>
    /// <param name="guildId">ID of the guild.</param>
    /// <returns>A tuple containing success status and ordered list of reaction role messages.</returns>
    public async Task<(bool Success, List<ReactionRoleMessage>? Messages)> Get(ulong guildId)
    {
        var reactRoles = await guildSettings.GetReactionRoles(guildId);
        var orderedList = reactRoles?.OrderBy(x => x.Index).ToList();
        return (orderedList is { Count: > 0 }, orderedList);
    }

    /// <summary>
    ///     Adds a new reaction role message to a guild.
    /// </summary>
    /// <param name="guildId">ID of the guild.</param>
    /// <param name="reactionRoleMessage">The reaction role message to add.</param>
    /// <returns>True if successful, false otherwise.</returns>
    public async Task<bool> Add(ulong guildId, ReactionRoleMessage reactionRoleMessage)
    {
        await using var db = await dbFactory.CreateConnectionAsync();

        reactionRoleMessage.GuildId = guildId;
        try
        {
            // Insert main message
            var id = await db.InsertWithInt32IdentityAsync(reactionRoleMessage).ConfigureAwait(false);
            reactionRoleMessage.Id = id;
            if (reactionRoleMessage.ReactionRoles != null && reactionRoleMessage.ReactionRoles.Any())
            {
                foreach (var rr in reactionRoleMessage.ReactionRoles)
                {
                    rr.ReactionRoleMessageId = reactionRoleMessage.Id; // Assign FK
                    await db.InsertAsync(rr).ConfigureAwait(false);
                }
            }

            guildSettings.ClearCacheForGuild(guildId);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to add ReactionRoleMessage for Guild {GuildId}", guildId);
            return false;
        }
    }

    /// <summary>
    ///     Removes a reaction role message and its associated reaction roles from a guild.
    /// </summary>
    /// <param name="guildId">The ID of the guild.</param>
    /// <param name="index">The 0-based index of the reaction role message to remove (based on ordered list).</param>
    public async Task Remove(ulong guildId, int index)
    {
        await using var db = await dbFactory.CreateConnectionAsync();

        // Get all messages for the guild ordered by Index, then select the one at the specified position
        var allMessages = await db.GetTable<ReactionRoleMessage>()
            .Where(x => x.GuildId == guildId)
            .OrderBy(x => x.Index)
            .ToListAsync().ConfigureAwait(false);

        if (index < 0 || index >= allMessages.Count)
            return;

        var messageToRemove = allMessages[index];

        try
        {
            await db.GetTable<ReactionRole>()
                .Where(rr => rr.ReactionRoleMessageId == messageToRemove.Id)
                .DeleteAsync().ConfigureAwait(false);

            await db.DeleteAsync(messageToRemove).ConfigureAwait(false);

            guildSettings.ClearCacheForGuild(guildId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to remove ReactionRoleMessage at index {Index} for Guild {GuildId}", index,
                guildId);
        }
    }

    /// <summary>
    ///     Removes a reaction role message and its reaction roles by ID, scoped to a guild.
    /// </summary>
    /// <param name="guildId">The ID of the guild that owns the message.</param>
    /// <param name="reactionRoleMessageId">The ID of the reaction role message row.</param>
    /// <returns>True when the message row was deleted.</returns>
    public async Task<bool> RemoveByIdAsync(ulong guildId, int reactionRoleMessageId)
    {
        await using var db = await dbFactory.CreateConnectionAsync();

        try
        {
            var exists = await db.GetTable<ReactionRoleMessage>()
                .AnyAsync(x => x.Id == reactionRoleMessageId && x.GuildId == guildId).ConfigureAwait(false);
            if (!exists)
                return false;

            await db.GetTable<ReactionRole>()
                .Where(rr => rr.ReactionRoleMessageId == reactionRoleMessageId)
                .DeleteAsync().ConfigureAwait(false);

            var deleted = await db.GetTable<ReactionRoleMessage>()
                .Where(x => x.Id == reactionRoleMessageId && x.GuildId == guildId)
                .DeleteAsync().ConfigureAwait(false);

            guildSettings.ClearCacheForGuild(guildId);
            return deleted > 0;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to remove ReactionRoleMessage {Id} for Guild {GuildId}",
                reactionRoleMessageId, guildId);
            return false;
        }
    }

    /// <summary>
    ///     Sets a role's icon to an emoji, a custom emoji, an image link or an attached image, or removes it.
    /// </summary>
    /// <param name="guild">The guild the role belongs to.</param>
    /// <param name="role">The role to change.</param>
    /// <param name="icon">The emoji, image link or "none". Empty to use the attached image.</param>
    /// <param name="attachmentUrl">The link of an image attached to the command, if any.</param>
    /// <returns>What happened, so the caller can reply.</returns>
    public async Task<RoleIconResult> SetRoleIconAsync(SocketGuild guild, IRole role, string? icon,
        string? attachmentUrl)
    {
        if (role.Position >= guild.CurrentUser.Hierarchy)
            return RoleIconResult.Hierarchy;

        icon = icon?.Trim();
        var removing = icon is not null && icon.ToLowerInvariant() is "none" or "remove" or "clear";
        Stream? stream = null;
        string? emoji = null;
        try
        {
            if (!removing)
            {
                if (!guild.Features.HasFeature(GuildFeature.RoleIcons))
                    return RoleIconResult.NoFeature;

                if (RoleIconSource(icon, attachmentUrl) is { } url)
                {
                    stream = await DownloadIconAsync(url).ConfigureAwait(false);
                    if (stream == null)
                        return RoleIconResult.DownloadFailed;
                }
                else if (!string.IsNullOrEmpty(icon) && icon.Length <= 16 && !icon.Any(char.IsAsciiLetterOrDigit))
                {
                    emoji = icon;
                }
                else
                {
                    return RoleIconResult.Usage;
                }
            }

            await role.ModifyAsync(x =>
            {
                if (stream != null)
                    x.Icon = new Discord.Image(stream);
                else if (emoji != null)
                    x.Emoji = new Emoji(emoji);
                else
                {
                    if (role.Icon != null)
                        x.Icon = new Optional<Discord.Image?>(null);
                    if (role.Emoji != null)
                        x.Emoji = new Optional<Emoji>(null);
                }
            }).ConfigureAwait(false);
            return removing ? RoleIconResult.Removed : RoleIconResult.Set;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not set the icon of role {RoleId} in {GuildId}", role.Id, guild.Id);
            return RoleIconResult.Failed;
        }
        finally
        {
            if (stream != null)
                await stream.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     Works out which image link, if any, a role icon argument points to.
    /// </summary>
    /// <param name="icon">The icon argument the user gave.</param>
    /// <param name="attachmentUrl">The link of an image attached to the command, if any.</param>
    /// <returns>The image link, or null when the argument is not an image.</returns>
    private static string? RoleIconSource(string? icon, string? attachmentUrl)
    {
        if (string.IsNullOrEmpty(icon))
            return attachmentUrl;

        if (Emote.TryParse(icon, out var emote))
            return emote.Url;

        return Uri.TryCreate(icon, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? icon
            : null;
    }

    /// <summary>
    ///     Downloads an image for use as a role icon.
    /// </summary>
    /// <param name="url">The image link.</param>
    /// <returns>The image data, or null when it is not an image or is too large.</returns>
    private async Task<MemoryStream?> DownloadIconAsync(string url)
    {
        try
        {
            using var response = await IconHttp.GetAsync(url, HttpCompletionOption.ResponseHeadersRead)
                .ConfigureAwait(false);
            var type = response.Content.Headers.ContentType?.MediaType;
            if (!response.IsSuccessStatusCode || type is null || !type.StartsWith("image/"))
                return null;

            if (response.Content.Headers.ContentLength > MaxRoleIconBytes)
                return null;

            await using var body = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            var image = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while ((read = await body.ReadAsync(chunk).ConfigureAwait(false)) > 0)
            {
                if (image.Length + read > MaxRoleIconBytes)
                    return null;

                image.Write(chunk, 0, read);
            }

            if (image.Length == 0)
                return null;

            image.Position = 0;
            return image;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not download role icon {Url}", url);
            return null;
        }
    }

    /// <summary>
    ///     Opens the connection for a role icon download, and refuses a host that resolves to an address
    ///     that is not public.
    /// </summary>
    /// <param name="context">The connection being opened.</param>
    /// <param name="token">Cancels the connection attempt.</param>
    /// <returns>The connected stream.</returns>
    private static async ValueTask<Stream> ConnectToPublicHostAsync(SocketsHttpConnectionContext context,
        CancellationToken token)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token).ConfigureAwait(false);
        if (addresses.Length == 0 || addresses.Any(MinecraftService.IsPrivateOrReserved))
            throw new HttpRequestException($"{context.DnsEndPoint.Host} is not a public host");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(addresses[0], context.DnsEndPoint.Port), token)
                .ConfigureAwait(false);
            return new NetworkStream(socket, true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

/// <summary>
///     The outcome of trying to change a role's icon.
/// </summary>
public enum RoleIconResult
{
    /// <summary>The icon was set.</summary>
    Set,

    /// <summary>The icon was removed.</summary>
    Removed,

    /// <summary>The role is above the bot's highest role.</summary>
    Hierarchy,

    /// <summary>The server cannot use role icons.</summary>
    NoFeature,

    /// <summary>The image could not be downloaded or is not allowed.</summary>
    DownloadFailed,

    /// <summary>The argument was not an emoji, image link or attachment.</summary>
    Usage,

    /// <summary>Discord rejected the change.</summary>
    Failed
}