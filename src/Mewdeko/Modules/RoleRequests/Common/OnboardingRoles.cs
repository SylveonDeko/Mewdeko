namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     One answer to an onboarding question and the roles it grants.
/// </summary>
/// <param name="Id">The option ID.</param>
/// <param name="RoleIds">The roles the option grants.</param>
public sealed record OnboardingOptionData(ulong Id, IReadOnlyList<ulong> RoleIds);

/// <summary>
///     One onboarding question.
/// </summary>
/// <param name="Id">The prompt ID.</param>
/// <param name="SingleSelect">Whether a member can pick only one option.</param>
/// <param name="Options">The answers.</param>
public sealed record OnboardingPromptData(ulong Id, bool SingleSelect, IReadOnlyList<OnboardingOptionData> Options);

/// <summary>
///     The roles to change to grant or take one onboarding role.
/// </summary>
/// <param name="ToAdd">Roles to give.</param>
/// <param name="ToRemove">Roles to take.</param>
public sealed record OnboardingRolePlan(IReadOnlyList<ulong> ToAdd, IReadOnlyList<ulong> ToRemove);

/// <summary>
///     Works out role changes for roles granted by server onboarding.
/// </summary>
public static class OnboardingRolePlanner
{
    /// <summary>
    ///     Lists the roles that onboarding options grant.
    /// </summary>
    /// <param name="prompts">The onboarding questions.</param>
    /// <returns>Each distinct role granted.</returns>
    public static IReadOnlyList<ulong> GrantedRoles(IEnumerable<OnboardingPromptData> prompts)
    {
        return prompts.SelectMany(p => p.Options).SelectMany(o => o.RoleIds).Distinct().ToList();
    }

    /// <summary>
    ///     Plans giving a role. When the role sits in a single select question, the roles of that question's other
    ///     options are taken away, as picking another answer would.
    /// </summary>
    /// <param name="prompts">The onboarding questions.</param>
    /// <param name="roleId">The role to give.</param>
    /// <param name="heldRoleIds">The roles the member has now.</param>
    /// <returns>The roles to give and take, or null when onboarding does not grant the role.</returns>
    public static OnboardingRolePlan? PlanAdd(IEnumerable<OnboardingPromptData> prompts, ulong roleId,
        IReadOnlyCollection<ulong> heldRoleIds)
    {
        var granted = false;
        var remove = new List<ulong>();
        foreach (var prompt in prompts)
        {
            var chosen = prompt.Options.Where(o => o.RoleIds.Contains(roleId)).ToList();
            if (chosen.Count == 0)
                continue;

            granted = true;
            if (!prompt.SingleSelect)
                continue;

            var keep = chosen.SelectMany(o => o.RoleIds).ToHashSet();
            foreach (var role in prompt.Options.Except(chosen).SelectMany(o => o.RoleIds))
            {
                if (!keep.Contains(role) && heldRoleIds.Contains(role) && !remove.Contains(role))
                    remove.Add(role);
            }
        }

        return granted ? new OnboardingRolePlan([roleId], remove) : null;
    }

    /// <summary>
    ///     Plans taking a role.
    /// </summary>
    /// <param name="prompts">The onboarding questions.</param>
    /// <param name="roleId">The role to take.</param>
    /// <returns>The roles to give and take, or null when onboarding does not grant the role.</returns>
    public static OnboardingRolePlan? PlanRemove(IEnumerable<OnboardingPromptData> prompts, ulong roleId)
    {
        return GrantedRoles(prompts).Contains(roleId) ? new OnboardingRolePlan([], [roleId]) : null;
    }
}

/// <summary>
///     Remembers each server's onboarding questions for a few minutes. A failed fetch counts as no onboarding roles
///     and is not retried until the entry expires.
/// </summary>
public sealed class OnboardingRoleCache
{
    private static readonly IReadOnlyList<OnboardingPromptData> None = [];

    private readonly TimeProvider clock;
    private readonly ConcurrentDictionary<ulong, Entry> entries = new();
    private readonly Func<ulong, Task<IReadOnlyList<OnboardingPromptData>>> fetch;
    private readonly TimeSpan failureLifetime;
    private readonly TimeSpan lifetime;

    /// <summary>
    ///     Initializes a new instance of the <see cref="OnboardingRoleCache" /> class.
    /// </summary>
    /// <param name="fetch">Reads a server's onboarding questions from Discord.</param>
    /// <param name="clock">The clock that decides what time it is.</param>
    /// <param name="lifetime">How long a result stays fresh.</param>
    /// <param name="failureLifetime">How long a failed fetch stays before another try.</param>
    public OnboardingRoleCache(Func<ulong, Task<IReadOnlyList<OnboardingPromptData>>> fetch, TimeProvider clock,
        TimeSpan lifetime, TimeSpan failureLifetime)
    {
        this.fetch = fetch;
        this.clock = clock;
        this.lifetime = lifetime;
        this.failureLifetime = failureLifetime;
    }

    /// <summary>
    ///     Gets a server's onboarding questions.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="refresh">Whether to fetch again whatever is stored.</param>
    /// <returns>The questions, or none when the fetch failed.</returns>
    public async Task<IReadOnlyList<OnboardingPromptData>> GetAsync(ulong guildId, bool refresh = false)
    {
        var now = clock.GetUtcNow();
        if (!refresh && entries.TryGetValue(guildId, out var current) && current.ExpiresAt > now)
            return (await current.Task.ConfigureAwait(false)).Prompts;

        var created = new Entry(LoadAsync(guildId), now + lifetime);
        entries[guildId] = created;
        var result = await created.Task.ConfigureAwait(false);
        if (result.Failed)
            entries[guildId] = created with { ExpiresAt = now + failureLifetime };
        return result.Prompts;
    }

    /// <summary>
    ///     Forgets a server's stored questions.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    public void Forget(ulong guildId)
    {
        entries.TryRemove(guildId, out _);
    }

    private async Task<Result> LoadAsync(ulong guildId)
    {
        try
        {
            return new Result(await fetch(guildId).ConfigureAwait(false), false);
        }
        catch (Exception)
        {
            return new Result(None, true);
        }
    }

    private sealed record Result(IReadOnlyList<OnboardingPromptData> Prompts, bool Failed);

    private sealed record Entry(Task<Result> Task, DateTimeOffset ExpiresAt);
}
