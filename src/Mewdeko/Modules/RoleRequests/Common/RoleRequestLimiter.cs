namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     The limits a server sets on how often the bot answers role requests.
/// </summary>
/// <param name="CooldownSeconds">Seconds a member waits between replies, 0 for none.</param>
/// <param name="ChannelCapPerMinute">Most replies a channel gets per minute, 0 for no cap.</param>
/// <param name="BackoffThreshold">Requests inside the window that put a member in backoff, 0 for never.</param>
/// <param name="BackoffWindowSeconds">Seconds that requests are counted over.</param>
/// <param name="BackoffSeconds">Seconds a member in backoff is ignored.</param>
public sealed record RoleRequestLimits(
    int CooldownSeconds,
    int ChannelCapPerMinute,
    int BackoffThreshold,
    int BackoffWindowSeconds,
    int BackoffSeconds);

/// <summary>
///     The answer to whether a request may get a reply.
/// </summary>
public enum RoleRequestVerdict
{
    /// <summary>
    ///     The bot may reply.
    /// </summary>
    Allowed,

    /// <summary>
    ///     The member got a reply too recently.
    /// </summary>
    Cooldown,

    /// <summary>
    ///     The channel has had its replies for this minute.
    /// </summary>
    ChannelBusy,

    /// <summary>
    ///     The member asked too often and is being ignored for a while.
    /// </summary>
    BackedOff
}

/// <summary>
///     Keeps count of requests in memory to apply a member cooldown, a channel cap and a backoff. Tracked state is
///     bounded and old entries are dropped.
/// </summary>
public sealed class RoleRequestLimiter
{
    private const int PruneEvery = 512;
    private static readonly TimeSpan ChannelWindow = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MemberRetention = TimeSpan.FromHours(2);

    private readonly Dictionary<ulong, ChannelState> channels = new();
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private readonly int maxChannels;
    private readonly int maxMembers;
    private readonly Dictionary<(ulong GuildId, ulong UserId), MemberState> members = new();
    private int calls;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RoleRequestLimiter" /> class.
    /// </summary>
    /// <param name="clock">The clock that decides what time it is.</param>
    /// <param name="maxMembers">The most members tracked at once.</param>
    /// <param name="maxChannels">The most channels tracked at once.</param>
    public RoleRequestLimiter(TimeProvider clock, int maxMembers = 20000, int maxChannels = 5000)
    {
        this.clock = clock;
        this.maxMembers = Math.Max(16, maxMembers);
        this.maxChannels = Math.Max(16, maxChannels);
    }

    /// <summary>
    ///     Gets how many members are tracked right now.
    /// </summary>
    public int TrackedMembers
    {
        get
        {
            lock (gate)
                return members.Count;
        }
    }

    /// <summary>
    ///     Gets how many channels are tracked right now.
    /// </summary>
    public int TrackedChannels
    {
        get
        {
            lock (gate)
                return channels.Count;
        }
    }

    /// <summary>
    ///     Counts a request and says whether it may get a reply. A member in backoff is not counted again. Requests
    ///     held back by the cooldown still count toward backoff, which is what catches someone repeating themselves. An
    ///     allowed request is recorded as a reply.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="channelId">The channel ID.</param>
    /// <param name="userId">The member ID.</param>
    /// <param name="limits">The guild's limits.</param>
    /// <returns>Whether to reply and, if not, which limit applied.</returns>
    public RoleRequestVerdict TryAcquire(ulong guildId, ulong channelId, ulong userId, RoleRequestLimits limits)
    {
        var now = clock.GetUtcNow();
        lock (gate)
        {
            if (++calls % PruneEvery == 0)
                PruneLocked(now);

            var key = (guildId, userId);
            if (!members.TryGetValue(key, out var member))
            {
                EnsureRoom(now);
                members[key] = member = new MemberState();
            }

            member.LastSeen = now;
            if (member.BackoffUntil > now)
                return RoleRequestVerdict.BackedOff;

            if (limits.BackoffThreshold > 0)
            {
                var window = TimeSpan.FromSeconds(Math.Max(1, limits.BackoffWindowSeconds));
                while (member.Attempts.Count > 0 && now - member.Attempts.Peek() > window)
                    member.Attempts.Dequeue();

                member.Attempts.Enqueue(now);
                if (member.Attempts.Count >= limits.BackoffThreshold)
                {
                    member.Attempts.Clear();
                    member.BackoffUntil = now + TimeSpan.FromSeconds(Math.Max(1, limits.BackoffSeconds));
                    return RoleRequestVerdict.BackedOff;
                }
            }

            if (limits.CooldownSeconds > 0 && member.LastReply is { } last &&
                now - last < TimeSpan.FromSeconds(limits.CooldownSeconds))
                return RoleRequestVerdict.Cooldown;

            ChannelState? channel = null;
            if (limits.ChannelCapPerMinute > 0)
            {
                if (!channels.TryGetValue(channelId, out channel))
                {
                    EnsureChannelRoom(now);
                    channels[channelId] = channel = new ChannelState();
                }

                while (channel.Replies.Count > 0 && now - channel.Replies.Peek() >= ChannelWindow)
                    channel.Replies.Dequeue();

                if (channel.Replies.Count >= limits.ChannelCapPerMinute)
                    return RoleRequestVerdict.ChannelBusy;
            }

            member.LastReply = now;
            channel?.Replies.Enqueue(now);
            return RoleRequestVerdict.Allowed;
        }
    }

    /// <summary>
    ///     Drops tracked state that no longer affects any decision.
    /// </summary>
    public void Prune()
    {
        lock (gate)
            PruneLocked(clock.GetUtcNow());
    }

    private void EnsureRoom(DateTimeOffset now)
    {
        if (members.Count < maxMembers)
            return;

        PruneLocked(now);
        if (members.Count < maxMembers)
            return;

        var drop = members.OrderBy(x => x.Value.LastSeen).Take(Math.Max(1, maxMembers / 10)).Select(x => x.Key)
            .ToList();
        foreach (var key in drop)
            members.Remove(key);
    }

    private void EnsureChannelRoom(DateTimeOffset now)
    {
        if (channels.Count < maxChannels)
            return;

        PruneLocked(now);
        if (channels.Count < maxChannels)
            return;

        var drop = channels.OrderBy(x => x.Value.Replies.Count == 0 ? DateTimeOffset.MinValue : x.Value.Replies.Peek())
            .Take(Math.Max(1, maxChannels / 10)).Select(x => x.Key).ToList();
        foreach (var key in drop)
            channels.Remove(key);
    }

    private void PruneLocked(DateTimeOffset now)
    {
        var staleMembers = members
            .Where(x => x.Value.BackoffUntil <= now && now - x.Value.LastSeen > MemberRetention)
            .Select(x => x.Key)
            .ToList();
        foreach (var key in staleMembers)
            members.Remove(key);

        var staleChannels = channels
            .Where(x => x.Value.Replies.Count == 0 ||
                        now - x.Value.Replies.Last() >= ChannelWindow)
            .Select(x => x.Key)
            .ToList();
        foreach (var key in staleChannels)
            channels.Remove(key);
    }

    private sealed class MemberState
    {
        public Queue<DateTimeOffset> Attempts { get; } = new();
        public DateTimeOffset LastSeen { get; set; }
        public DateTimeOffset? LastReply { get; set; }
        public DateTimeOffset BackoffUntil { get; set; }
    }

    private sealed class ChannelState
    {
        public Queue<DateTimeOffset> Replies { get; } = new();
    }
}
