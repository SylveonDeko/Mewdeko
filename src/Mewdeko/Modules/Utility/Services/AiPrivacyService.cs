using System.Threading;
using DataModel;
using LinqToDB;
using LinqToDB.Async;
using Mewdeko.Common.ModuleBehaviors;

namespace Mewdeko.Modules.Utility.Services;

/// <summary>
///     Keeps each member's choice to stay out of AI lookups and removes stored AI conversations once they go quiet.
/// </summary>
public class AiPrivacyService : INService, IReadyExecutor
{
    /// <summary>
    ///     How long a conversation is kept after its last message.
    /// </summary>
    public static readonly TimeSpan ConversationLifetime = TimeSpan.FromHours(1);

    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(15);

    private readonly IDataConnectionFactory dbFactory;
    private readonly SemaphoreSlim loadLock = new(1, 1);
    private readonly ILogger<AiPrivacyService> logger;
    private HashSet<ulong>? optedOut;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AiPrivacyService" /> class.
    /// </summary>
    /// <param name="dbFactory">The database connection factory.</param>
    /// <param name="logger">The logger instance.</param>
    public AiPrivacyService(IDataConnectionFactory dbFactory, ILogger<AiPrivacyService> logger)
    {
        this.dbFactory = dbFactory;
        this.logger = logger;
    }

    /// <inheritdoc />
    public Task OnReadyAsync()
    {
        _ = Task.Run(SweepLoopAsync);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     Whether a member has opted out of AI lookups.
    /// </summary>
    /// <param name="userId">The member's user ID.</param>
    /// <returns>True when the member's messages must stay out of AI lookups.</returns>
    public async Task<bool> IsOptedOutAsync(ulong userId)
    {
        return (await LoadAsync()).Contains(userId);
    }

    /// <summary>
    ///     Gets every member who has opted out of AI lookups.
    /// </summary>
    /// <returns>The user IDs.</returns>
    public async Task<IReadOnlySet<ulong>> GetOptedOutAsync()
    {
        return await LoadAsync();
    }

    /// <summary>
    ///     Records a member's choice about AI lookups.
    /// </summary>
    /// <param name="userId">The member's user ID.</param>
    /// <param name="optOut">True to opt out, false to opt back in.</param>
    /// <returns>A task that completes when the choice is saved.</returns>
    public async Task SetOptOutAsync(ulong userId, bool optOut)
    {
        var current = await LoadAsync();
        await using var db = await dbFactory.CreateConnectionAsync();
        await db.AiOptOuts.Where(x => x.UserId == userId).DeleteAsync();
        if (optOut)
            await db.InsertAsync(new AiOptOut
            {
                UserId = userId, DateAdded = DateTime.UtcNow
            });

        var next = new HashSet<ulong>(current);
        if (optOut)
            next.Add(userId);
        else
            next.Remove(userId);
        optedOut = next;
    }

    /// <summary>
    ///     Deletes the stored AI conversations that have had no message for longer than
    ///     <see cref="ConversationLifetime" />.
    /// </summary>
    /// <returns>How many conversations were removed.</returns>
    public async Task<int> DeleteExpiredConversationsAsync()
    {
        var cutoff = DateTime.UtcNow - ConversationLifetime;
        await using var db = await dbFactory.CreateConnectionAsync();
        var expired = await db.AiConversations
            .Where(c => !db.AiMessages.Any(m => m.ConversationId == c.Id && m.DateAdded != null &&
                                               m.DateAdded > cutoff))
            .Select(c => c.Id)
            .ToListAsync();
        if (expired.Count == 0)
            return 0;

        await db.AiMessages.Where(m => expired.Contains(m.ConversationId)).DeleteAsync();
        return await db.AiConversations.Where(c => expired.Contains(c.Id)).DeleteAsync();
    }

    private async Task<HashSet<ulong>> LoadAsync()
    {
        if (optedOut is { } loaded)
            return loaded;

        await loadLock.WaitAsync();
        try
        {
            if (optedOut is { } raced)
                return raced;

            await using var db = await dbFactory.CreateConnectionAsync();
            var ids = await db.AiOptOuts.Select(x => x.UserId).ToListAsync();
            return optedOut = ids.ToHashSet();
        }
        finally
        {
            loadLock.Release();
        }
    }

    private async Task SweepLoopAsync()
    {
        using var timer = new PeriodicTimer(SweepInterval);
        do
        {
            try
            {
                var removed = await DeleteExpiredConversationsAsync();
                if (removed > 0)
                    logger.LogInformation("Removed {Count} expired AI conversations", removed);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not remove expired AI conversations");
            }
        } while (await timer.WaitForNextTickAsync());
    }
}
