using System.Globalization;

namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     Where a role a member may request comes from.
/// </summary>
public enum RoleRequestSource
{
    /// <summary>
    ///     The self assignable roles.
    /// </summary>
    SelfAssignable,

    /// <summary>
    ///     An active role menu.
    /// </summary>
    RoleMenu,

    /// <summary>
    ///     A reaction role message.
    /// </summary>
    ReactionRole,

    /// <summary>
    ///     A server onboarding question.
    /// </summary>
    Onboarding
}

/// <summary>
///     One thing the bot offers a member: add a role or remove it.
/// </summary>
/// <param name="RoleId">The role.</param>
/// <param name="Remove">Whether the offer takes the role away.</param>
/// <param name="Flipped">Whether this is the opposite of what the member asked for.</param>
public sealed record RoleOffer(ulong RoleId, bool Remove, bool Flipped);

/// <summary>
///     Decides what to offer for the roles a member named.
/// </summary>
public static class RoleOfferPlanner
{
    /// <summary>
    ///     Offers a removal for a role the member holds and an addition for one they do not. When that is the opposite
    ///     of what they asked for, the offer is marked flipped so the reply can say so.
    /// </summary>
    /// <param name="intent">What the member asked for.</param>
    /// <param name="roleIds">The roles they named.</param>
    /// <param name="heldRoleIds">The roles they hold now.</param>
    /// <returns>One offer per role, in the order named.</returns>
    public static IReadOnlyList<RoleOffer> Plan(RoleRequestIntent intent, IEnumerable<ulong> roleIds,
        IReadOnlyCollection<ulong> heldRoleIds)
    {
        var wantsRemoval = intent == RoleRequestIntent.Remove;
        return roleIds.Distinct()
            .Select(id =>
            {
                var remove = heldRoleIds.Contains(id);
                return new RoleOffer(id, remove, remove != wantsRemoval);
            })
            .ToList();
    }
}

/// <summary>
///     Builds and reads the custom IDs on a request reply. They carry who asked and when the offer lapses, so no state
///     is kept on the bot.
/// </summary>
public static class RoleRequestIds
{
    /// <summary>
    ///     The pattern that matches every button.
    /// </summary>
    public const string ButtonPattern = "rolereq:b:*:*:*:*";

    /// <summary>
    ///     The pattern that matches the select menu.
    /// </summary>
    public const string SelectPattern = "rolereq:s:*:*";

    /// <summary>
    ///     Builds a button ID.
    /// </summary>
    /// <param name="remove">Whether the button removes the role.</param>
    /// <param name="userId">The member who asked.</param>
    /// <param name="roleId">The role.</param>
    /// <param name="expiresAt">When the button stops working.</param>
    /// <returns>The custom ID.</returns>
    public static string Button(bool remove, ulong userId, ulong roleId, DateTimeOffset expiresAt)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"rolereq:b:{(remove ? 'r' : 'a')}:{userId}:{roleId}:{expiresAt.ToUnixTimeSeconds()}");
    }

    /// <summary>
    ///     Builds the select menu ID.
    /// </summary>
    /// <param name="userId">The member who asked.</param>
    /// <param name="expiresAt">When the menu stops working.</param>
    /// <returns>The custom ID.</returns>
    public static string Select(ulong userId, DateTimeOffset expiresAt)
    {
        return string.Create(CultureInfo.InvariantCulture, $"rolereq:s:{userId}:{expiresAt.ToUnixTimeSeconds()}");
    }

    /// <summary>
    ///     Builds a select menu option value.
    /// </summary>
    /// <param name="remove">Whether the option removes the role.</param>
    /// <param name="roleId">The role.</param>
    /// <returns>The value.</returns>
    public static string Value(bool remove, ulong roleId)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{(remove ? 'r' : 'a')}:{roleId}");
    }

    /// <summary>
    ///     Reads the parts of a button ID.
    /// </summary>
    /// <param name="action">"a" for add or "r" for remove.</param>
    /// <param name="userId">The member who asked.</param>
    /// <param name="roleId">The role.</param>
    /// <param name="expiry">When the button stops working.</param>
    /// <param name="offer">What the button does.</param>
    /// <param name="owner">The member who asked.</param>
    /// <param name="expiresAt">When the button stops working.</param>
    /// <returns>Whether the parts were valid.</returns>
    public static bool TryParseButton(string action, string userId, string roleId, string expiry, out RoleOffer offer,
        out ulong owner, out DateTimeOffset expiresAt)
    {
        offer = new RoleOffer(0, false, false);
        owner = 0;
        expiresAt = default;
        if (action is not ("a" or "r") || !ulong.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out owner) ||
            !ulong.TryParse(roleId, NumberStyles.None, CultureInfo.InvariantCulture, out var role) ||
            !long.TryParse(expiry, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            return false;

        offer = new RoleOffer(role, action == "r", false);
        expiresAt = DateTimeOffset.FromUnixTimeSeconds(seconds);
        return true;
    }

    /// <summary>
    ///     Reads the parts of the select menu ID.
    /// </summary>
    /// <param name="userId">The member who asked.</param>
    /// <param name="expiry">When the menu stops working.</param>
    /// <param name="owner">The member who asked.</param>
    /// <param name="expiresAt">When the menu stops working.</param>
    /// <returns>Whether the parts were valid.</returns>
    public static bool TryParseSelect(string userId, string expiry, out ulong owner, out DateTimeOffset expiresAt)
    {
        expiresAt = default;
        if (!ulong.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out owner) ||
            !long.TryParse(expiry, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            return false;

        expiresAt = DateTimeOffset.FromUnixTimeSeconds(seconds);
        return true;
    }

    /// <summary>
    ///     Reads a select menu option value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="offer">What the option does.</param>
    /// <returns>Whether the value was valid.</returns>
    public static bool TryParseValue(string? value, out RoleOffer offer)
    {
        offer = new RoleOffer(0, false, false);
        var parts = value?.Split(':');
        if (parts is not { Length: 2 } || parts[0] is not ("a" or "r") ||
            !ulong.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var role))
            return false;

        offer = new RoleOffer(role, parts[0] == "r", false);
        return true;
    }
}
