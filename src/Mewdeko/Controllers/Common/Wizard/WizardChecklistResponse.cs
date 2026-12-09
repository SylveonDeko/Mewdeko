namespace Mewdeko.Controllers.Common.Wizard;

/// <summary>
///     The ids of the getting started checklist items.
/// </summary>
public static class WizardChecklistIds
{
    /// <summary>
    ///     A welcome message is set up.
    /// </summary>
    public const string Welcome = "welcome";

    /// <summary>
    ///     A logging or moderation log channel is set.
    /// </summary>
    public const string Logging = "logging";

    /// <summary>
    ///     A role menu or a self assignable role exists.
    /// </summary>
    public const string Roles = "roles";

    /// <summary>
    ///     Automod or a basic moderation filter is on.
    /// </summary>
    public const string Automod = "automod";

    /// <summary>
    ///     Level up messages are customised.
    /// </summary>
    public const string XpNotifications = "xp-notifications";

    /// <summary>
    ///     The setup wizard was completed.
    /// </summary>
    public const string Wizard = "wizard";
}

/// <summary>
///     One item of the getting started checklist.
/// </summary>
public class WizardChecklistItem
{
    /// <summary>
    ///     The item id, one of <see cref="WizardChecklistIds" />.
    /// </summary>
    public string Id { get; set; } = "";

    /// <summary>
    ///     Whether the item is already configured.
    /// </summary>
    public bool Done { get; set; }
}

/// <summary>
///     The getting started checklist state of a guild.
/// </summary>
public class WizardChecklistResponse
{
    /// <summary>
    ///     Guild ID.
    /// </summary>
    public ulong GuildId { get; set; }

    /// <summary>
    ///     Whether the checklist should be shown. False once the wizard is completed, the checklist is dismissed
    ///     or every item is done.
    /// </summary>
    public bool Visible { get; set; }

    /// <summary>
    ///     The checklist items. Empty when the checklist is not visible.
    /// </summary>
    public WizardChecklistItem[] Items { get; set; } = [];
}
