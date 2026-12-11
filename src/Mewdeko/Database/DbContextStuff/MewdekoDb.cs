using System.Data;
using System.Threading;
using DataModel;
using LinqToDB;
using LinqToDB.Data;
using Mewdeko.Database.L2DB;
using Embed = DataModel.Embed;
using Poll = DataModel.Poll;
using SelectMenuOption = DataModel.SelectMenuOption;

namespace Mewdeko.Database.DbContextStuff;

/// <summary>
///     Main data access class for Mewdeko using LinqToDB.
///     Provides access to all database tables.
/// </summary>
public class MewdekoDb : DataConnection
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MewdekoDb" /> class using pre-configured options.
    /// </summary>
    /// <param name="options">The configured LinqToDB data options.</param>
    public MewdekoDb(DataOptions options)
        : base(options)
    {
        // Set connection to close after each operation for better connection pooling
        (this as IDataContext).CloseAfterUse = true;
    }

    /// <inheritdoc />
    public override DataConnectionTransaction BeginTransaction()
    {
        var transaction = base.BeginTransaction();
        SyncCloseAfterUse();
        return transaction;
    }

    /// <inheritdoc />
    public override DataConnectionTransaction BeginTransaction(IsolationLevel isolationLevel)
    {
        var transaction = base.BeginTransaction(isolationLevel);
        SyncCloseAfterUse();
        return transaction;
    }

    /// <inheritdoc />
    public override async Task<DataConnectionTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        var transaction = await base.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        SyncCloseAfterUse();
        return transaction;
    }

    /// <inheritdoc />
    public override async Task<DataConnectionTransaction> BeginTransactionAsync(IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        var transaction = await base.BeginTransactionAsync(isolationLevel, cancellationToken).ConfigureAwait(false);
        SyncCloseAfterUse();
        return transaction;
    }

    /// <inheritdoc />
    public override void CommitTransaction()
    {
        base.CommitTransaction();
        SyncCloseAfterUse();
    }

    /// <inheritdoc />
    public override async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        await base.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
        SyncCloseAfterUse();
    }

    /// <inheritdoc />
    public override void RollbackTransaction()
    {
        base.RollbackTransaction();
        SyncCloseAfterUse();
    }

    /// <inheritdoc />
    public override async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        await base.RollbackTransactionAsync(cancellationToken).ConfigureAwait(false);
        SyncCloseAfterUse();
    }

    /// <inheritdoc />
    public override void DisposeTransaction()
    {
        base.DisposeTransaction();
        SyncCloseAfterUse();
    }

    /// <inheritdoc />
    public override async Task DisposeTransactionAsync()
    {
        await base.DisposeTransactionAsync().ConfigureAwait(false);
        SyncCloseAfterUse();
    }

    /// <summary>
    ///     Keeps the connection open while a transaction is running. linq2db closes the connection after every query
    ///     when <see cref="IDataContext.CloseAfterUse" /> is set, and closing it disposes the open transaction, which
    ///     rolls back everything written so far and runs the rest of the work outside the transaction.
    /// </summary>
    private void SyncCloseAfterUse()
    {
        (this as IDataContext).CloseAfterUse = Transaction is null;
    }

    /// <summary>
    ///     Counters that chat trigger responses read and increment through %counter% placeholders.
    /// </summary>
    public ITable<ChatTriggerCounter> ChatTriggerCounters => this.GetTable<ChatTriggerCounter>();

    /// <summary>
    ///     Analytics metric buckets at 1, 5 and 60 minute resolution.
    /// </summary>
    public ITable<AnalyticsBucket> AnalyticsBuckets
    {
        get
        {
            return this.GetTable<AnalyticsBucket>();
        }
    }

    /// <summary>
    ///     Analytics raw command and interaction executions.
    /// </summary>
    public ITable<AnalyticsCommandInvocation> AnalyticsCommandInvocations
    {
        get
        {
            return this.GetTable<AnalyticsCommandInvocation>();
        }
    }

    /// <summary>
    ///     Analytics hourly feature use per guild.
    /// </summary>
    public ITable<AnalyticsFeatureActivity> AnalyticsFeatureActivities
    {
        get
        {
            return this.GetTable<AnalyticsFeatureActivity>();
        }
    }

    /// <summary>
    ///     Analytics hourly gateway event counts per guild.
    /// </summary>
    public ITable<AnalyticsGuildActivity> AnalyticsGuildActivities
    {
        get
        {
            return this.GetTable<AnalyticsGuildActivity>();
        }
    }

    /// <summary>
    ///     Analytics raw security relevant guild events.
    /// </summary>
    public ITable<AnalyticsGuildEventLog> AnalyticsGuildEventLogs
    {
        get
        {
            return this.GetTable<AnalyticsGuildEventLog>();
        }
    }

    /// <summary>
    ///     Analytics distinct error messages per hour.
    /// </summary>
    public ITable<AnalyticsErrorSample> AnalyticsErrorSamples
    {
        get
        {
            return this.GetTable<AnalyticsErrorSample>();
        }
    }

    /// <summary>
    ///     Analytics nightly fleet snapshots.
    /// </summary>
    public ITable<AnalyticsDailySnapshot> AnalyticsDailySnapshots
    {
        get
        {
            return this.GetTable<AnalyticsDailySnapshot>();
        }
    }

    /// <summary>
    ///     Analytics daily metric totals.
    /// </summary>
    public ITable<AnalyticsDailyTotal> AnalyticsDailyTotals
    {
        get
        {
            return this.GetTable<AnalyticsDailyTotal>();
        }
    }

    /// <summary>
    ///     Analytics nightly configuration census.
    /// </summary>
    public ITable<AnalyticsConfigCensus> AnalyticsConfigCensuses
    {
        get
        {
            return this.GetTable<AnalyticsConfigCensus>();
        }
    }

    /// <summary>
    ///     Analytics dashboard page views.
    /// </summary>
    public ITable<AnalyticsPageView> AnalyticsPageViews
    {
        get
        {
            return this.GetTable<AnalyticsPageView>();
        }
    }

    /// <summary>
    ///     Analytics metric registry.
    /// </summary>
    public ITable<AnalyticsMetricRegistry> AnalyticsMetricRegistries
    {
        get
        {
            return this.GetTable<AnalyticsMetricRegistry>();
        }
    }

    /// <summary>
    ///     Analytics alert rules.
    /// </summary>
    public ITable<AnalyticsAlertRule> AnalyticsAlertRules
    {
        get
        {
            return this.GetTable<AnalyticsAlertRule>();
        }
    }

    /// <summary>
    ///     Analytics alert live state per rule and group.
    /// </summary>
    public ITable<AnalyticsAlertState> AnalyticsAlertStates
    {
        get
        {
            return this.GetTable<AnalyticsAlertState>();
        }
    }

    /// <summary>
    ///     Analytics alert state transitions.
    /// </summary>
    public ITable<AnalyticsAlertEvent> AnalyticsAlertEvents
    {
        get
        {
            return this.GetTable<AnalyticsAlertEvent>();
        }
    }

    /// <summary>
    ///     Feedback collected from guild owners after the bot was removed from their server.
    /// </summary>
    public ITable<GuildLeaveFeedback> GuildLeaveFeedbacks
    {
        get
        {
            return this.GetTable<GuildLeaveFeedback>();
        }
    }

    /// <summary>
    ///     Servers the bot has left whose data is queued for purging after a grace period.
    /// </summary>
    public ITable<GuildDataRetention> GuildDataRetention
    {
        get
        {
            return this.GetTable<GuildDataRetention>();
        }
    }

    /// <summary>
    ///     Feature requests submitted from the dashboard.
    /// </summary>
    public ITable<FeatureRequest> FeatureRequests
    {
        get
        {
            return this.GetTable<FeatureRequest>();
        }
    }

    /// <summary>
    ///     Upvotes on feature requests, one row per user and request.
    /// </summary>
    public ITable<FeatureRequestVote> FeatureRequestVotes
    {
        get
        {
            return this.GetTable<FeatureRequestVote>();
        }
    }

    /// <summary>
    ///     Table for accessing scheduled ticket deletions
    /// </summary>
    public ITable<ScheduledTicketDeletion> ScheduledTicketDeletions => this.GetTable<ScheduledTicketDeletion>();

    /// <summary>
    ///     Gets the global user balances table.
    /// </summary>
    public ITable<GlobalUserBalance> GlobalUserBalances => this.GetTable<GlobalUserBalance>();

    /// <summary>
    ///     Gets the invite counts table.
    /// </summary>
    public ITable<InviteCount> InviteCounts => this.GetTable<InviteCount>();

    /// <summary>
    ///     Gets the tickets table.
    /// </summary>
    public ITable<Ticket> Tickets => this.GetTable<Ticket>();

    /// <summary>
    ///     Gets the custom voice channels table.
    /// </summary>
    public ITable<CustomVoiceChannel> CustomVoiceChannels => this.GetTable<CustomVoiceChannel>();

    /// <summary>
    ///     Gets the custom voice configs table.
    /// </summary>
    public ITable<CustomVoiceConfig> CustomVoiceConfigs => this.GetTable<CustomVoiceConfig>();

    /// <summary>
    ///     Gets the user voice preferences table.
    /// </summary>
    public ITable<UserVoicePreference> UserVoicePreferences => this.GetTable<UserVoicePreference>();

    /// <summary>
    ///     Gets the case notes table.
    /// </summary>
    public ITable<CaseNote> CaseNotes => this.GetTable<CaseNote>();

    /// <summary>
    ///     Gets the chat logs table.
    /// </summary>
    public ITable<ChatLog> ChatLogs => this.GetTable<ChatLog>();

    /// <summary>
    ///     Gets the dashboard audit log table.
    /// </summary>
    public ITable<DashboardAuditLog> DashboardAuditLogs => this.GetTable<DashboardAuditLog>();

    /// <summary>
    ///     Gets the restricted dashboard access grants table.
    /// </summary>
    public ITable<DashboardAccess> DashboardAccesses
    {
        get
        {
            return this.GetTable<DashboardAccess>();
        }
    }

    /// <summary>
    ///     Gets the per-section access levels for dashboard access grants.
    /// </summary>
    public ITable<DashboardAccessSection> DashboardAccessSections
    {
        get
        {
            return this.GetTable<DashboardAccessSection>();
        }
    }

    /// <summary>
    ///     Gets the explicit dashboard access managers table.
    /// </summary>
    public ITable<DashboardAccessManager> DashboardAccessManagers
    {
        get
        {
            return this.GetTable<DashboardAccessManager>();
        }
    }

    /// <summary>
    ///     Gets the per-guild dashboard access settings table.
    /// </summary>
    public ITable<DashboardAccessSettings> DashboardAccessSettings
    {
        get
        {
            return this.GetTable<DashboardAccessSettings>();
        }
    }

    /// <summary>
    ///     Gets the ticket cases table.
    /// </summary>
    public ITable<TicketCase> TicketCases => this.GetTable<TicketCase>();

    /// <summary>
    ///     Gets the guild user XP data table.
    /// </summary>
    public ITable<GuildUserXp> GuildUserXps => this.GetTable<GuildUserXp>();

    /// <summary>
    ///     Gets the guild XP settings table.
    /// </summary>
    public ITable<GuildXpSetting> GuildXpSettings => this.GetTable<GuildXpSetting>();

    /// <summary>
    ///     Gets the XP boost events table.
    /// </summary>
    public ITable<XpBoostEvent> XpBoostEvents => this.GetTable<XpBoostEvent>();

    /// <summary>
    ///     Gets the XP channel multipliers table.
    /// </summary>
    public ITable<XpChannelMultiplier> XpChannelMultipliers => this.GetTable<XpChannelMultiplier>();

    /// <summary>
    ///     Gets the XP competition entries table.
    /// </summary>
    public ITable<XpCompetitionEntry> XpCompetitionEntries => this.GetTable<XpCompetitionEntry>();

    /// <summary>
    ///     Gets the XP competition rewards table.
    /// </summary>
    public ITable<XpCompetitionReward> XpCompetitionRewards => this.GetTable<XpCompetitionReward>();

    /// <summary>
    ///     Gets the XP competitions table.
    /// </summary>
    public ITable<XpCompetition> XpCompetitions => this.GetTable<XpCompetition>();

    /// <summary>
    ///     Gets the guild configurations table.
    /// </summary>
    public ITable<GuildConfig> GuildConfigs => this.GetTable<GuildConfig>();

    /// <summary>
    ///     Gets the guild bot profiles table.
    /// </summary>
    public ITable<GuildBotProfile> GuildBotProfiles
    {
        get
        {
            return this.GetTable<GuildBotProfile>();
        }
    }

    /// <summary>
    ///     Gets the AFK table.
    /// </summary>
    public ITable<Afk> Afks => this.GetTable<Afk>();

    /// <summary>
    ///     Gets the AI conversations table.
    /// </summary>
    public ITable<AiConversation> AiConversations => this.GetTable<AiConversation>();

    /// <summary>
    ///     Gets the AI messages table.
    /// </summary>
    public ITable<AiMessage> AiMessages => this.GetTable<AiMessage>();

    /// <summary>
    ///     Gets the anti-alt settings table.
    /// </summary>
    public ITable<AntiAltSetting> AntiAltSettings => this.GetTable<AntiAltSetting>();

    /// <summary>
    ///     Gets the anti-mass mention settings table.
    /// </summary>
    public ITable<AntiMassMentionSetting> AntiMassMentionSettings => this.GetTable<AntiMassMentionSetting>();

    /// <summary>
    ///     Gets the anti-mass-post settings table.
    /// </summary>
    public ITable<AntiMassPostSetting> AntiMassPostSettings
    {
        get
        {
            return this.GetTable<AntiMassPostSetting>();
        }
    }

    /// <summary>
    ///     Gets the anti-mass-post ignored roles table.
    /// </summary>
    public ITable<AntiMassPostIgnoredRole> AntiMassPostIgnoredRoles
    {
        get
        {
            return this.GetTable<AntiMassPostIgnoredRole>();
        }
    }

    /// <summary>
    ///     Gets the anti-mass-post ignored users table.
    /// </summary>
    public ITable<AntiMassPostIgnoredUser> AntiMassPostIgnoredUsers
    {
        get
        {
            return this.GetTable<AntiMassPostIgnoredUser>();
        }
    }

    /// <summary>
    ///     Gets the anti-mass-post ignored channels table.
    /// </summary>
    public ITable<AntiMassPostIgnoredChannel> AntiMassPostIgnoredChannels
    {
        get
        {
            return this.GetTable<AntiMassPostIgnoredChannel>();
        }
    }

    /// <summary>
    ///     Gets the anti-mass-post link whitelist table.
    /// </summary>
    public ITable<AntiMassPostLinkWhitelist> AntiMassPostLinkWhitelists
    {
        get
        {
            return this.GetTable<AntiMassPostLinkWhitelist>();
        }
    }

    /// <summary>
    ///     Gets the anti-mass-post link blacklist table.
    /// </summary>
    public ITable<AntiMassPostLinkBlacklist> AntiMassPostLinkBlacklists
    {
        get
        {
            return this.GetTable<AntiMassPostLinkBlacklist>();
        }
    }

    /// <summary>
    ///     Gets the anti-external-app settings table.
    /// </summary>
    public ITable<AntiExternalAppSetting> AntiExternalAppSettings
    {
        get
        {
            return this.GetTable<AntiExternalAppSetting>();
        }
    }

    /// <summary>
    ///     Gets the bridged channels table.
    /// </summary>
    public ITable<ChannelBridge> ChannelBridges
    {
        get
        {
            return this.GetTable<ChannelBridge>();
        }
    }

    /// <summary>
    ///     Gets the bridge pairs table.
    /// </summary>
    public ITable<BridgePair> BridgePairs
    {
        get
        {
            return this.GetTable<BridgePair>();
        }
    }

    /// <summary>
    ///     Gets the bridge proposals table.
    /// </summary>
    public ITable<BridgeProposal> BridgeProposals
    {
        get
        {
            return this.GetTable<BridgeProposal>();
        }
    }

    /// <summary>
    ///     Gets the auto reaction rules table.
    /// </summary>
    public ITable<AutoReaction> AutoReactions
    {
        get
        {
            return this.GetTable<AutoReaction>();
        }
    }

    /// <summary>
    ///     Gets the auto reaction settings table.
    /// </summary>
    public ITable<AutoReactionSetting> AutoReactionSettings
    {
        get
        {
            return this.GetTable<AutoReactionSetting>();
        }
    }

    /// <summary>
    ///     Gets the server templates table.
    /// </summary>
    public ITable<ServerTemplate> ServerTemplates
    {
        get
        {
            return this.GetTable<ServerTemplate>();
        }
    }

    /// <summary>
    ///     Gets the moderation cases table.
    /// </summary>
    public ITable<ModCase> ModCases
    {
        get
        {
            return this.GetTable<ModCase>();
        }
    }

    /// <summary>
    ///     Gets the case and report channel settings table.
    /// </summary>
    public ITable<ModCaseSetting> ModCaseSettings
    {
        get
        {
            return this.GetTable<ModCaseSetting>();
        }
    }

    /// <summary>
    ///     Gets the report cooldowns table.
    /// </summary>
    public ITable<ModReportCooldown> ModReportCooldowns
    {
        get
        {
            return this.GetTable<ModReportCooldown>();
        }
    }

    /// <summary>
    ///     Gets the staff notes table.
    /// </summary>
    public ITable<ModNote> ModNotes
    {
        get
        {
            return this.GetTable<ModNote>();
        }
    }

    /// <summary>
    ///     Gets the punishment reason aliases table.
    /// </summary>
    public ITable<ModReasonAlias> ModReasonAliases
    {
        get
        {
            return this.GetTable<ModReasonAlias>();
        }
    }

    /// <summary>
    ///     Gets the custom punishment DM templates table.
    /// </summary>
    public ITable<PunishDmTemplate> PunishDmTemplates
    {
        get
        {
            return this.GetTable<PunishDmTemplate>();
        }
    }

    /// <summary>
    ///     Gets the table of each guild's peak online member count.
    /// </summary>
    public ITable<GuildPeakOnline> GuildPeakOnline
    {
        get
        {
            return this.GetTable<GuildPeakOnline>();
        }
    }

    /// <summary>
    ///     Gets the table of per-guild embed colours.
    /// </summary>
    public ITable<GuildEmbedColor> GuildEmbedColors
    {
        get
        {
            return this.GetTable<GuildEmbedColor>();
        }
    }

    /// <summary>
    ///     Gets the join role timeout settings table.
    /// </summary>
    public ITable<JoinRoleTimeoutSetting> JoinRoleTimeoutSettings
    {
        get
        {
            return this.GetTable<JoinRoleTimeoutSetting>();
        }
    }

    /// <summary>
    ///     Gets the automations table.
    /// </summary>
    public ITable<Automation> Automations
    {
        get
        {
            return this.GetTable<Automation>();
        }
    }

    /// <summary>
    ///     Gets the table of automation runs.
    /// </summary>
    public ITable<AutomationRun> AutomationRuns
    {
        get
        {
            return this.GetTable<AutomationRun>();
        }
    }

    /// <summary>
    ///     Gets the table of members counting down toward a join role timeout.
    /// </summary>
    public ITable<JoinRoleTimeoutPending> JoinRoleTimeoutPending
    {
        get
        {
            return this.GetTable<JoinRoleTimeoutPending>();
        }
    }

    /// <summary>
    ///     Gets the sticky templates table.
    /// </summary>
    public ITable<StickyTemplate> StickyTemplates
    {
        get
        {
            return this.GetTable<StickyTemplate>();
        }
    }

    /// <summary>
    ///     Gets the command reply redirects table.
    /// </summary>
    public ITable<CommandReplyRedirect> CommandReplyRedirects
    {
        get
        {
            return this.GetTable<CommandReplyRedirect>();
        }
    }

    /// <summary>
    ///     Gets the table of member timeouts being watched for their end.
    /// </summary>
    public ITable<TrackedTimeout> TrackedTimeouts
    {
        get
        {
            return this.GetTable<TrackedTimeout>();
        }
    }

    /// <summary>
    ///     Gets the AutoMod follow-ups table.
    /// </summary>
    public ITable<AutoModFollowUp> AutoModFollowUps
    {
        get
        {
            return this.GetTable<AutoModFollowUp>();
        }
    }

    /// <summary>
    ///     Gets the table of channels that are locked or hidden.
    /// </summary>
    public ITable<ChannelTimedAction> ChannelTimedActions
    {
        get
        {
            return this.GetTable<ChannelTimedAction>();
        }
    }

    /// <summary>
    ///     Gets the table of AutoMod rule triggers per member.
    /// </summary>
    public ITable<AutoModHit> AutoModHits
    {
        get
        {
            return this.GetTable<AutoModHit>();
        }
    }

    /// <summary>
    ///     Gets the table of voice channels linked to text channels.
    /// </summary>
    public ITable<VoiceTextLink> VoiceTextLinks
    {
        get
        {
            return this.GetTable<VoiceTextLink>();
        }
    }

    /// <summary>
    ///     Gets the server backups table.
    /// </summary>
    public ITable<ServerBackup> ServerBackups
    {
        get
        {
            return this.GetTable<ServerBackup>();
        }
    }

    /// <summary>
    ///     Gets the auto-purge settings table.
    /// </summary>
    public ITable<AutoPurgeSetting> AutoPurgeSettings
    {
        get
        {
            return this.GetTable<AutoPurgeSetting>();
        }
    }

    /// <summary>
    ///     Gets the link fixing settings table.
    /// </summary>
    public ITable<LinkFixSetting> LinkFixSettings
    {
        get
        {
            return this.GetTable<LinkFixSetting>();
        }
    }

    /// <summary>
    ///     Gets the table of data imported from other bots.
    /// </summary>
    public ITable<DataImport> DataImports
    {
        get
        {
            return this.GetTable<DataImport>();
        }
    }

    /// <summary>
    ///     Gets the anti-image-hash settings table.
    /// </summary>
    public ITable<AntiImageHashSetting> AntiImageHashSettings
    {
        get
        {
            return this.GetTable<AntiImageHashSetting>();
        }
    }

    /// <summary>
    ///     Gets the blocked image hashes table.
    /// </summary>
    public ITable<BannedImageHash> BannedImageHashes
    {
        get
        {
            return this.GetTable<BannedImageHash>();
        }
    }

    /// <summary>
    ///     Gets the anti-image-hash ignored roles table.
    /// </summary>
    public ITable<AntiImageHashIgnoredRole> AntiImageHashIgnoredRoles
    {
        get
        {
            return this.GetTable<AntiImageHashIgnoredRole>();
        }
    }

    /// <summary>
    ///     Gets the anti-image-hash ignored channels table.
    /// </summary>
    public ITable<AntiImageHashIgnoredChannel> AntiImageHashIgnoredChannels
    {
        get
        {
            return this.GetTable<AntiImageHashIgnoredChannel>();
        }
    }

    /// <summary>
    ///     Gets the anti-post-channel settings table.
    /// </summary>
    public ITable<AntiPostChannelSetting> AntiPostChannelSettings
    {
        get
        {
            return this.GetTable<AntiPostChannelSetting>();
        }
    }

    /// <summary>
    ///     Gets the anti-post-channel channels table.
    /// </summary>
    public ITable<AntiPostChannelChannel> AntiPostChannelChannels
    {
        get
        {
            return this.GetTable<AntiPostChannelChannel>();
        }
    }

    /// <summary>
    ///     Gets the anti-post-channel ignored roles table.
    /// </summary>
    public ITable<AntiPostChannelIgnoredRole> AntiPostChannelIgnoredRoles
    {
        get
        {
            return this.GetTable<AntiPostChannelIgnoredRole>();
        }
    }

    /// <summary>
    ///     Gets the anti-post-channel ignored users table.
    /// </summary>
    public ITable<AntiPostChannelIgnoredUser> AntiPostChannelIgnoredUsers
    {
        get
        {
            return this.GetTable<AntiPostChannelIgnoredUser>();
        }
    }

    /// <summary>
    ///     Gets the anti-raid settings table.
    /// </summary>
    public ITable<AntiRaidSetting> AntiRaidSettings => this.GetTable<AntiRaidSetting>();

    /// <summary>
    ///     Gets the anti-spam ignores table.
    /// </summary>
    public ITable<AntiSpamIgnore> AntiSpamIgnores => this.GetTable<AntiSpamIgnore>();

    /// <summary>
    ///     Gets the anti-spam settings table.
    /// </summary>
    public ITable<AntiSpamSetting> AntiSpamSettings => this.GetTable<AntiSpamSetting>();

    /// <summary>
    ///     Gets the automod rule settings table.
    /// </summary>
    public ITable<AutomodRuleSetting> AutomodRuleSettings => this.GetTable<AutomodRuleSetting>();

    /// <summary>
    ///     Gets the automod extra settings table.
    /// </summary>
    public ITable<AutomodExtraSetting> AutomodExtraSettings => this.GetTable<AutomodExtraSetting>();

    /// <summary>
    ///     Gets the automod link limits table.
    /// </summary>
    public ITable<AutomodLinkLimit> AutomodLinkLimits => this.GetTable<AutomodLinkLimit>();

    /// <summary>
    ///     Gets the auth codes table.
    /// </summary>
    public ITable<AuthCode> AuthCodes => this.GetTable<AuthCode>();

    /// <summary>
    ///     Gets the auto-ban roles table.
    /// </summary>
    public ITable<AutoBanRole> AutoBanRoles => this.GetTable<AutoBanRole>();

    /// <summary>
    ///     Gets the auto-ban words table.
    /// </summary>
    public ITable<AutoBanWord> AutoBanWords => this.GetTable<AutoBanWord>();

    /// <summary>
    ///     Gets the auto commands table.
    /// </summary>
    public ITable<AutoCommand> AutoCommands => this.GetTable<AutoCommand>();

    /// <summary>
    ///     Gets the auto publish table.
    /// </summary>
    public ITable<AutoPublish> AutoPublishes => this.GetTable<AutoPublish>();

    /// <summary>
    ///     Gets the ban templates table.
    /// </summary>
    public ITable<BanTemplate> BanTemplates => this.GetTable<BanTemplate>();

    /// <summary>
    ///     Gets the birthday configurations table.
    /// </summary>
    public ITable<BirthdayConfig> BirthdayConfigs => this.GetTable<BirthdayConfig>();

    /// <summary>
    ///     Gets the blacklist table.
    /// </summary>
    public ITable<Blacklist> Blacklists => this.GetTable<Blacklist>();

    /// <summary>
    ///     Gets the blacklisted permissions table.
    /// </summary>
    public ITable<BlacklistedPermission> BlacklistedPermissions => this.GetTable<BlacklistedPermission>();

    /// <summary>
    ///     Gets the blacklisted roles table.
    /// </summary>
    public ITable<BlacklistedRole> BlacklistedRoles => this.GetTable<BlacklistedRole>();

    /// <summary>
    ///     Gets the bot instances table.
    /// </summary>
    public ITable<BotInstance> BotInstances => this.GetTable<BotInstance>();

    /// <summary>
    ///     Gets the guild ownership table, which assigns guilds to bot instances.
    /// </summary>
    public ITable<GuildOwnership> GuildOwnerships => this.GetTable<GuildOwnership>();

    /// <summary>
    ///     Gets the custom bot slots table.
    /// </summary>
    public ITable<CustomBotSlot> CustomBotSlots => this.GetTable<CustomBotSlot>();

    /// <summary>
    ///     Gets the custom bot secrets table, which holds each custom bot's encrypted token and container.
    /// </summary>
    public ITable<CustomBotSecret> CustomBotSecrets => this.GetTable<CustomBotSecret>();

    /// <summary>
    ///     Gets the stored Ko-fi payments table.
    /// </summary>
    public ITable<KofiPayment> KofiPayments => this.GetTable<KofiPayment>();

    /// <summary>
    ///     Gets the bot reviews table.
    /// </summary>
    public ITable<BotReview> BotReviews => this.GetTable<BotReview>();

    /// <summary>
    ///     Gets the chat triggers table.
    /// </summary>
    public ITable<ChatTrigger> ChatTriggers => this.GetTable<ChatTrigger>();

    /// <summary>
    ///     Gets the command aliases table.
    /// </summary>
    public ITable<CommandAlias> CommandAliases => this.GetTable<CommandAlias>();

    /// <summary>
    ///     Gets the command cooldowns table.
    /// </summary>
    public ITable<CommandCooldown> CommandCooldowns => this.GetTable<CommandCooldown>();

    /// <summary>
    ///     Gets the command stats table.
    /// </summary>
    public ITable<CommandStat> CommandStats => this.GetTable<CommandStat>();

    /// <summary>
    ///     Gets the confessions table.
    /// </summary>
    public ITable<Confession> Confessions => this.GetTable<Confession>();

    /// <summary>
    ///     Gets the COPR monitors table.
    /// </summary>
    public ITable<CoprMonitor> CoprMonitors
    {
        get
        {
            return this.GetTable<CoprMonitor>();
        }
    }

    /// <summary>
    ///     Gets the delete message on command channels table.
    /// </summary>
    public ITable<DelMsgOnCmdChannel> DelMsgOnCmdChannels => this.GetTable<DelMsgOnCmdChannel>();

    /// <summary>
    ///     Gets the Discord permission overrides table.
    /// </summary>
    public ITable<DiscordPermOverride> DiscordPermOverrides => this.GetTable<DiscordPermOverride>();

    /// <summary>
    ///     Gets the Discord users table.
    /// </summary>
    public ITable<DiscordUser> DiscordUsers => this.GetTable<DiscordUser>();

    /// <summary>
    ///     Gets the embeds table.
    /// </summary>
    public ITable<Embed> Embeds => this.GetTable<Embed>();

    /// <summary>
    ///     Gets the embed builder webhook personas table.
    /// </summary>
    public ITable<EmbedWebhookPersona> EmbedWebhookPersonas
    {
        get
        {
            return this.GetTable<EmbedWebhookPersona>();
        }
    }

    /// <summary>
    ///     Gets the feed subscriptions table.
    /// </summary>
    public ITable<FeedSub> FeedSubs => this.GetTable<FeedSub>();

    /// <summary>
    ///     Gets the filter invites channel IDs table.
    /// </summary>
    public ITable<FilterInvitesChannelId> FilterInvitesChannelIds => this.GetTable<FilterInvitesChannelId>();

    /// <summary>
    ///     Gets the filter links channel IDs table.
    /// </summary>
    public ITable<FilterLinksChannelId> FilterLinksChannelIds => this.GetTable<FilterLinksChannelId>();

    /// <summary>
    ///     Gets the filter words channel IDs table.
    /// </summary>
    public ITable<FilterWordsChannelId> FilterWordsChannelIds => this.GetTable<FilterWordsChannelId>();

    /// <summary>
    ///     Gets the filtered words table.
    /// </summary>
    public ITable<FilteredWord> FilteredWords => this.GetTable<FilteredWord>();

    /// <summary>
    ///     Gets the followed streams table.
    /// </summary>
    public ITable<FollowedStream> FollowedStreams => this.GetTable<FollowedStream>();

    /// <summary>
    ///     Gets the table of live stream messages being edited in place.
    /// </summary>
    public ITable<TrackedStreamMessage> TrackedStreamMessages => this.GetTable<TrackedStreamMessage>();

    /// <summary>
    ///     Gets the giveaway users table.
    /// </summary>
    public ITable<GiveawayUser> GiveawayUsers => this.GetTable<GiveawayUser>();

    /// <summary>
    ///     Gets the giveaways table.
    /// </summary>
    public ITable<Giveaway> Giveaways => this.GetTable<Giveaway>();

    /// <summary>
    ///     Gets the group names table.
    /// </summary>
    public ITable<GroupName> GroupNames => this.GetTable<GroupName>();

    /// <summary>
    ///     Gets the guild AI configs table.
    /// </summary>
    public ITable<GuildAiConfig> GuildAiConfigs => this.GetTable<GuildAiConfig>();

    /// <summary>
    ///     Gets the guild repeaters table.
    /// </summary>
    public ITable<GuildRepeater> GuildRepeaters => this.GetTable<GuildRepeater>();

    /// <summary>
    ///     Gets the guild ticket settings table.
    /// </summary>
    public ITable<GuildTicketSetting> GuildTicketSettings => this.GetTable<GuildTicketSetting>();

    /// <summary>
    ///     Gets the guild user balances table.
    /// </summary>
    public ITable<GuildUserBalance> GuildUserBalances => this.GetTable<GuildUserBalance>();

    /// <summary>
    ///     Gets the currency action cooldowns table.
    /// </summary>
    public ITable<CurrencyCooldown> CurrencyCooldowns => this.GetTable<CurrencyCooldown>();

    /// <summary>
    ///     Gets the per-guild economy configuration table.
    /// </summary>
    public ITable<CurrencyConfig> CurrencyConfigs => this.GetTable<CurrencyConfig>();

    /// <summary>
    ///     Gets the currency shop items table.
    /// </summary>
    public ITable<ShopItem> ShopItems => this.GetTable<ShopItem>();

    /// <summary>
    ///     Gets the card design library table.
    /// </summary>
    public ITable<CardDesign> CardDesigns => this.GetTable<CardDesign>();

    /// <summary>
    ///     Gets the member card design settings table.
    /// </summary>
    public ITable<CardDesignSetting> CardDesignSettings => this.GetTable<CardDesignSetting>();

    /// <summary>
    ///     Gets the card design ownership table.
    /// </summary>
    public ITable<CardDesignOwner> CardDesignOwners => this.GetTable<CardDesignOwner>();

    /// <summary>
    ///     Gets the equipped card designs table.
    /// </summary>
    public ITable<EquippedCardDesign> EquippedCardDesigns => this.GetTable<EquippedCardDesign>();

    /// <summary>
    ///     Gets the user shop inventory table.
    /// </summary>
    public ITable<UserInventoryItem> UserInventoryItems => this.GetTable<UserInventoryItem>();

    /// <summary>
    ///     Gets the scheduled economy boosts table.
    /// </summary>
    public ITable<EconomyBoost> EconomyBoosts => this.GetTable<EconomyBoost>();

    /// <summary>
    ///     Gets the highlight settings table.
    /// </summary>
    public ITable<HighlightSetting> HighlightSettings => this.GetTable<HighlightSetting>();

    /// <summary>
    ///     Gets the highlights table.
    /// </summary>
    public ITable<Highlight> Highlights => this.GetTable<Highlight>();

    /// <summary>
    ///     Gets the ignored log channels table.
    /// </summary>
    public ITable<IgnoredLogChannel> IgnoredLogChannels => this.GetTable<IgnoredLogChannel>();

    /// <summary>
    ///     Gets the invite count settings table.
    /// </summary>
    public ITable<InviteCountSetting> InviteCountSettings => this.GetTable<InviteCountSetting>();

    /// <summary>
    ///     Gets the invited by table.
    /// </summary>
    public ITable<InvitedBy> InvitedBies => this.GetTable<InvitedBy>();

    /// <summary>
    ///     Gets the invite tracking exclusions table (blacklisted inviters, hidden leaderboard members).
    /// </summary>
    public ITable<InviteTrackingExclusion> InviteTrackingExclusions
    {
        get
        {
            return this.GetTable<InviteTrackingExclusion>();
        }
    }

    /// <summary>
    ///     Gets the invite labels table.
    /// </summary>
    public ITable<InviteLabel> InviteLabels
    {
        get
        {
            return this.GetTable<InviteLabel>();
        }
    }

    /// <summary>
    ///     Gets the join/leave logs table.
    /// </summary>
    public ITable<JoinLeaveLog> JoinLeaveLogs => this.GetTable<JoinLeaveLog>();

    /// <summary>
    ///     Gets the voice segments table (voice time with a retention window).
    /// </summary>
    public ITable<VoiceSegment> VoiceSegments
    {
        get
        {
            return this.GetTable<VoiceSegment>();
        }
    }

    /// <summary>
    ///     Gets the all time voice totals table.
    /// </summary>
    public ITable<VoiceTotal> VoiceTotals
    {
        get
        {
            return this.GetTable<VoiceTotal>();
        }
    }

    /// <summary>
    ///     Gets the hourly guild member and status snapshots table.
    /// </summary>
    public ITable<GuildSnapshot> GuildSnapshots
    {
        get
        {
            return this.GetTable<GuildSnapshot>();
        }
    }

    /// <summary>
    ///     Gets the server stats settings table.
    /// </summary>
    public ITable<ServerStatsSetting> ServerStatsSettings
    {
        get
        {
            return this.GetTable<ServerStatsSetting>();
        }
    }

    /// <summary>
    ///     Gets the server stats exclusions table.
    /// </summary>
    public ITable<ServerStatsExclusion> ServerStatsExclusions
    {
        get
        {
            return this.GetTable<ServerStatsExclusion>();
        }
    }

    /// <summary>
    ///     Gets the stats privacy opt outs table.
    /// </summary>
    public ITable<StatsPrivacyOptOut> StatsPrivacyOptOuts
    {
        get
        {
            return this.GetTable<StatsPrivacyOptOut>();
        }
    }

    /// <summary>
    ///     Gets the presence activity segments table (game and app time with a retention window).
    /// </summary>
    public ITable<ActivitySegment> ActivitySegments
    {
        get
        {
            return this.GetTable<ActivitySegment>();
        }
    }

    /// <summary>
    ///     Gets the all time presence activity totals table.
    /// </summary>
    public ITable<ActivityTotal> ActivityTotals
    {
        get
        {
            return this.GetTable<ActivityTotal>();
        }
    }

    /// <summary>
    ///     Gets the activity name filters table.
    /// </summary>
    public ITable<ActivityFilter> ActivityFilters
    {
        get
        {
            return this.GetTable<ActivityFilter>();
        }
    }

    /// <summary>
    ///     Gets the stat roles table.
    /// </summary>
    public ITable<StatRole> StatRoles
    {
        get
        {
            return this.GetTable<StatRole>();
        }
    }

    /// <summary>
    ///     Gets the live boards table (auto refreshing leaderboards and charts).
    /// </summary>
    public ITable<LiveBoard> LiveBoards
    {
        get
        {
            return this.GetTable<LiveBoard>();
        }
    }

    /// <summary>
    ///     Gets the server report settings table.
    /// </summary>
    public ITable<ServerReportSetting> ServerReportSettings
    {
        get
        {
            return this.GetTable<ServerReportSetting>();
        }
    }

    /// <summary>
    ///     Gets the lockdown channel permissions table.
    /// </summary>
    public ITable<LockdownChannelPermission> LockdownChannelPermissions => this.GetTable<LockdownChannelPermission>();

    /// <summary>
    ///     Gets the lockdown exemptions table.
    /// </summary>
    public ITable<LockdownExemption> LockdownExemptions => this.GetTable<LockdownExemption>();

    /// <summary>
    ///     Gets the join lockdown settings table.
    /// </summary>
    public ITable<LockdownJoinSetting> LockdownJoinSettings
    {
        get
        {
            return this.GetTable<LockdownJoinSetting>();
        }
    }

    /// <summary>
    ///     Gets the LoggingV2 table.
    /// </summary>
    public ITable<LoggingV2> LoggingV2 => this.GetTable<LoggingV2>();

    /// <summary>
    ///     Gets the message counts table.
    /// </summary>
    public ITable<MessageCount> MessageCounts => this.GetTable<MessageCount>();

    /// <summary>
    ///     Gets the message timestamps table.
    /// </summary>
    public ITable<MessageTimestamp> MessageTimestamps => this.GetTable<MessageTimestamp>();

    /// <summary>
    ///     Gets the multi-greets table.
    /// </summary>
    public ITable<MultiGreet> MultiGreets => this.GetTable<MultiGreet>();

    /// <summary>
    ///     Gets the music link auto-conversion channels table.
    /// </summary>
    public ITable<MusicLinkChannel> MusicLinkChannels
    {
        get
        {
            return this.GetTable<MusicLinkChannel>();
        }
    }

    /// <summary>
    ///     Gets the music player settings table.
    /// </summary>
    public ITable<MusicPlayerSetting> MusicPlayerSettings => this.GetTable<MusicPlayerSetting>();

    /// <summary>
    ///     Gets the music playlist tracks table.
    /// </summary>
    public ITable<MusicPlaylistTrack> MusicPlaylistTracks => this.GetTable<MusicPlaylistTrack>();

    /// <summary>
    ///     Gets the music playlists table.
    /// </summary>
    public ITable<MusicPlaylist> MusicPlaylists => this.GetTable<MusicPlaylist>();

    /// <summary>
    ///     Gets the muted user IDs table.
    /// </summary>
    public ITable<MutedUserId> MutedUserIds => this.GetTable<MutedUserId>();

    /// <summary>
    ///     Gets the note edits table.
    /// </summary>
    public ITable<NoteEdit> NoteEdits => this.GetTable<NoteEdit>();

    /// <summary>
    ///     Gets the NSFW blacklisted tags table.
    /// </summary>
    public ITable<NsfwBlacklistedTag> NsfwBlacklistedTags => this.GetTable<NsfwBlacklistedTag>();

    /// <summary>
    ///     Gets the owner only settings table.
    /// </summary>
    public ITable<OwnerOnly> OwnerOnlies => this.GetTable<OwnerOnly>();

    /// <summary>
    ///     Gets the panel buttons table.
    /// </summary>
    public ITable<PanelButton> PanelButtons => this.GetTable<PanelButton>();

    /// <summary>
    ///     Gets the panel select menus table.
    /// </summary>
    public ITable<PanelSelectMenu> PanelSelectMenus => this.GetTable<PanelSelectMenu>();

    /// <summary>
    ///     Gets the Permission table.
    /// </summary>
    public ITable<Permission> Permissions => this.GetTable<Permission>();

    /// <summary>
    ///     Gets the Permissions1 table.
    /// </summary>
    public ITable<Permission1> Permissions1 => this.GetTable<Permission1>();

    /// <summary>
    ///     Gets the playlist songs table.
    /// </summary>
    public ITable<PlaylistSong> PlaylistSongs => this.GetTable<PlaylistSong>();

    /// <summary>
    ///     Gets the polls table.
    /// </summary>
    public ITable<Poll> Polls => this.GetTable<Poll>();

    /// <summary>
    ///     Gets the poll votes table.
    /// </summary>
    public ITable<PollVote> PollVotes => this.GetTable<PollVote>();

    /// <summary>
    ///     Gets the poll options table.
    /// </summary>
    public ITable<PollOption> PollOptions => this.GetTable<PollOption>();

    /// <summary>
    ///     Gets the scheduled polls table.
    /// </summary>
    public ITable<ScheduledPoll> ScheduledPolls => this.GetTable<ScheduledPoll>();

    /// <summary>
    ///     Gets the publish user blacklist table.
    /// </summary>
    public ITable<PublishUserBlacklist> PublishUserBlacklists => this.GetTable<PublishUserBlacklist>();

    /// <summary>
    ///     Gets the publish word blacklist table.
    /// </summary>
    public ITable<PublishWordBlacklist> PublishWordBlacklists => this.GetTable<PublishWordBlacklist>();

    /// <summary>
    ///     Gets the quotes table.
    /// </summary>
    public ITable<Quote> Quotes => this.GetTable<Quote>();

    /// <summary>
    ///     Gets the reaction roles table.
    /// </summary>
    public ITable<ReactionRole> ReactionRoles => this.GetTable<ReactionRole>();

    /// <summary>
    ///     Gets the reaction role messages table.
    /// </summary>
    public ITable<ReactionRoleMessage> ReactionRoleMessages => this.GetTable<ReactionRoleMessage>();

    /// <summary>
    ///     Gets the reminders table.
    /// </summary>
    public ITable<Reminder> Reminders => this.GetTable<Reminder>();

    /// <summary>
    ///     Gets the role greets table.
    /// </summary>
    public ITable<RoleGreet> RoleGreets => this.GetTable<RoleGreet>();

    /// <summary>
    ///     Gets the role monitoring settings table.
    /// </summary>
    public ITable<RoleMonitoringSetting> RoleMonitoringSettings => this.GetTable<RoleMonitoringSetting>();

    /// <summary>
    ///     Gets the role state settings table.
    /// </summary>
    public ITable<RoleStateSetting> RoleStateSettings => this.GetTable<RoleStateSetting>();

    /// <summary>
    ///     Gets the rotating statuses table.
    /// </summary>
    public ITable<RotatingStatus> RotatingStatuses => this.GetTable<RotatingStatus>();

    /// <summary>
    ///     Gets the select menu options table.
    /// </summary>
    public ITable<SelectMenuOption> SelectMenuOptions => this.GetTable<SelectMenuOption>();

    /// <summary>
    ///     Gets the self-assignable roles table.
    /// </summary>
    public ITable<SelfAssignableRole> SelfAssignableRoles => this.GetTable<SelfAssignableRole>();

    /// <summary>
    ///     Gets the server recovery stores table.
    /// </summary>
    public ITable<ServerRecoveryStore> ServerRecoveryStores => this.GetTable<ServerRecoveryStore>();

    /// <summary>
    ///     Gets the starboard posts table.
    /// </summary>
    public ITable<StarboardPost> StarboardPosts => this.GetTable<StarboardPost>();

    /// <summary>
    ///     Gets the starboards table.
    /// </summary>
    public ITable<Starboard> Starboards => this.GetTable<Starboard>();

    /// <summary>
    ///     Gets the starboard statistics table.
    /// </summary>
    public ITable<StarboardStats> StarboardStats
    {
        get
        {
            return this.GetTable<StarboardStats>();
        }
    }

    /// <summary>
    ///     Gets the starboard reactions table.
    /// </summary>
    public ITable<StarboardReaction> StarboardReactions
    {
        get
        {
            return this.GetTable<StarboardReaction>();
        }
    }

    /// <summary>
    ///     Gets the status roles table.
    /// </summary>
    public ITable<StatusRole> StatusRoles => this.GetTable<StatusRole>();

    /// <summary>
    ///     Gets the stream role blacklisted users table.
    /// </summary>
    public ITable<StreamRoleBlacklistedUser> StreamRoleBlacklistedUsers => this.GetTable<StreamRoleBlacklistedUser>();

    /// <summary>
    ///     Gets the stream role settings table.
    /// </summary>
    public ITable<StreamRoleSetting> StreamRoleSettings => this.GetTable<StreamRoleSetting>();

    /// <summary>
    ///     Gets the stream role whitelisted users table.
    /// </summary>
    public ITable<StreamRoleWhitelistedUser> StreamRoleWhitelistedUsers => this.GetTable<StreamRoleWhitelistedUser>();

    /// <summary>
    ///     Gets the suggest threads table.
    /// </summary>
    public ITable<SuggestThread> SuggestThreads => this.GetTable<SuggestThread>();

    /// <summary>
    ///     Gets the suggest votes table.
    /// </summary>
    public ITable<SuggestVote> SuggestVotes => this.GetTable<SuggestVote>();

    /// <summary>
    ///     Gets the suggestions table.
    /// </summary>
    public ITable<Suggestion> Suggestions => this.GetTable<Suggestion>();

    /// <summary>
    ///     Gets the template table.
    /// </summary>
    public ITable<Template> Templates => this.GetTable<Template>();

    /// <summary>
    ///     Gets the template bars table.
    /// </summary>
    public ITable<TemplateBar> TemplateBars => this.GetTable<TemplateBar>();

    /// <summary>
    ///     Gets the template clubs table.
    /// </summary>
    public ITable<TemplateClub> TemplateClubs => this.GetTable<TemplateClub>();

    /// <summary>
    ///     Gets the template guilds table.
    /// </summary>
    public ITable<TemplateGuild> TemplateGuilds => this.GetTable<TemplateGuild>();

    /// <summary>
    ///     Gets the template users table.
    /// </summary>
    public ITable<TemplateUser> TemplateUsers => this.GetTable<TemplateUser>();

    /// <summary>
    ///     Gets the ticket notes table.
    /// </summary>
    public ITable<TicketNote> TicketNotes => this.GetTable<TicketNote>();

    /// <summary>
    ///     Gets the ticket panels table.
    /// </summary>
    public ITable<TicketPanel> TicketPanels => this.GetTable<TicketPanel>();

    /// <summary>
    ///     Gets the ticket priorities table.
    /// </summary>
    public ITable<TicketPriority> TicketPriorities => this.GetTable<TicketPriority>();

    /// <summary>
    ///     Gets the ticket tags table.
    /// </summary>
    public ITable<TicketTag> TicketTags => this.GetTable<TicketTag>();

    /// <summary>
    ///     Gets the transaction history table.
    /// </summary>
    public ITable<TransactionHistory> TransactionHistories => this.GetTable<TransactionHistory>();

    /// <summary>
    ///     Gets the daily challenges table.
    /// </summary>
    public ITable<DailyChallenge> DailyChallenges => this.GetTable<DailyChallenge>();

    /// <summary>
    ///     Gets the unban timers table.
    /// </summary>
    public ITable<UnbanTimer> UnbanTimers => this.GetTable<UnbanTimer>();

    /// <summary>
    ///     Gets the unmute timers table.
    /// </summary>
    public ITable<UnmuteTimer> UnmuteTimers => this.GetTable<UnmuteTimer>();

    /// <summary>
    ///     Gets the unrole timers table.
    /// </summary>
    public ITable<UnroleTimer> UnroleTimers => this.GetTable<UnroleTimer>();

    /// <summary>
    ///     Gets the user role states table.
    /// </summary>
    public ITable<UserRoleState> UserRoleStates => this.GetTable<UserRoleState>();

    /// <summary>
    ///     Gets the VC roles table.
    /// </summary>
    public ITable<VcRole> VcRoles => this.GetTable<VcRole>();

    /// <summary>
    ///     Gets the vote roles table.
    /// </summary>
    public ITable<VoteRole> VoteRoles => this.GetTable<VoteRole>();

    /// <summary>
    ///     Gets the votes table.
    /// </summary>
    public ITable<Vote> Votes => this.GetTable<Vote>();

    /// <summary>
    ///     Gets the warning punishments table.
    /// </summary>
    public ITable<WarningPunishment> WarningPunishments => this.GetTable<WarningPunishment>();

    /// <summary>
    ///     Gets the warning punishments 2 table.
    /// </summary>
    public ITable<WarningPunishment2> WarningPunishment2s => this.GetTable<WarningPunishment2>();

    /// <summary>
    ///     Gets the warnings table.
    /// </summary>
    public ITable<Warning> Warnings => this.GetTable<Warning>();

    /// <summary>
    ///     Gets the warnings 2 table.
    /// </summary>
    public ITable<Warnings2> Warnings2s => this.GetTable<Warnings2>();

    /// <summary>
    ///     Gets the whitelisted roles table.
    /// </summary>
    public ITable<WhitelistedRole> WhitelistedRoles => this.GetTable<WhitelistedRole>();

    /// <summary>
    ///     Gets the whitelisted users table.
    /// </summary>
    public ITable<WhitelistedUser> WhitelistedUsers => this.GetTable<WhitelistedUser>();

    /// <summary>
    ///     Gets the XP currency rewards table.
    /// </summary>
    public ITable<XpCurrencyReward> XpCurrencyRewards => this.GetTable<XpCurrencyReward>();

    /// <summary>
    ///     Gets the XP excluded items table.
    /// </summary>
    public ITable<XpExcludedItem> XpExcludedItems => this.GetTable<XpExcludedItem>();

    /// <summary>
    ///     Gets the XP role multipliers table.
    /// </summary>
    public ITable<XpRoleMultiplier> XpRoleMultipliers => this.GetTable<XpRoleMultiplier>();

    /// <summary>
    ///     Gets the XP role rewards table.
    /// </summary>
    public ITable<XpRoleReward> XpRoleRewards => this.GetTable<XpRoleReward>();

    /// <summary>
    ///     Gets the XP level-up messages table.
    /// </summary>
    public ITable<XpLevelUpMessage> XpLevelUpMessages
    {
        get
        {
            return this.GetTable<XpLevelUpMessage>();
        }
    }

    /// <summary>
    ///     Gets the XP level-up log table.
    /// </summary>
    public ITable<XpLevelUpLog> XpLevelUpLogs => this.GetTable<XpLevelUpLog>();

    /// <summary>
    ///     Gets the XP role trackings table.
    /// </summary>
    public ITable<XpRoleTracking> XpRoleTrackings => this.GetTable<XpRoleTracking>();

    /// <summary>
    ///     Gets the XP user snapshots table.
    /// </summary>
    public ITable<XpUserSnapshot> XpUserSnapshots => this.GetTable<XpUserSnapshot>();

    /// <summary>
    ///     Gets the EF migrations history table.
    /// </summary>
    public ITable<EfMigrationsHistory> EfMigrationsHistories => this.GetTable<EfMigrationsHistory>();

    /// <summary>
    ///     Gets the Patreon supporters table.
    /// </summary>
    public ITable<PatreonSupporter> PatreonSupporters => this.GetTable<PatreonSupporter>();

    /// <summary>
    ///     Gets the Patreon tiers table.
    /// </summary>
    public ITable<PatreonTier> PatreonTiers => this.GetTable<PatreonTier>();

    /// <summary>
    ///     Gets the Patreon goals table.
    /// </summary>
    public ITable<PatreonGoal> PatreonGoals => this.GetTable<PatreonGoal>();

    /// <summary>
    ///     Gets the ban message purge settings table.
    /// </summary>
    public ITable<BanPruneSetting> BanPruneSettings
    {
        get
        {
            return this.GetTable<BanPruneSetting>();
        }
    }

    /// <summary>
    ///     Gets the channel access gate configurations table.
    /// </summary>
    public ITable<ChannelAccessConfig> ChannelAccessConfigs
    {
        get
        {
            return this.GetTable<ChannelAccessConfig>();
        }
    }

    /// <summary>
    ///     Gets the channel access application questions table.
    /// </summary>
    public ITable<ChannelAccessQuestion> ChannelAccessQuestions
    {
        get
        {
            return this.GetTable<ChannelAccessQuestion>();
        }
    }

    /// <summary>
    ///     Gets the channel access applications table.
    /// </summary>
    public ITable<ChannelAccessApplication> ChannelAccessApplications
    {
        get
        {
            return this.GetTable<ChannelAccessApplication>();
        }
    }

    /// <summary>
    ///     Gets the channel access application answers table.
    /// </summary>
    public ITable<ChannelAccessAnswer> ChannelAccessAnswers
    {
        get
        {
            return this.GetTable<ChannelAccessAnswer>();
        }
    }

    /// <summary>
    ///     Gets the channel access votes table.
    /// </summary>
    public ITable<ChannelAccessVote> ChannelAccessVotes
    {
        get
        {
            return this.GetTable<ChannelAccessVote>();
        }
    }

    /// <summary>
    ///     Gets the channel access application blacklist table.
    /// </summary>
    public ITable<ChannelAccessBlacklist> ChannelAccessBlacklists
    {
        get
        {
            return this.GetTable<ChannelAccessBlacklist>();
        }
    }

    /// <summary>
    ///     Gets the todo lists table.
    /// </summary>
    public ITable<TodoList> TodoLists => this.GetTable<TodoList>();

    /// <summary>
    ///     Gets the todo items table.
    /// </summary>
    public ITable<TodoItem> TodoItems => this.GetTable<TodoItem>();

    /// <summary>
    ///     Gets the todo list permissions table.
    /// </summary>
    public ITable<TodoListPermission> TodoListPermissions => this.GetTable<TodoListPermission>();

    /// <summary>
    ///     Gets the user reputation table.
    /// </summary>
    public ITable<UserReputation> UserReputations
    {
        get
        {
            return this.GetTable<UserReputation>();
        }
    }

    /// <summary>
    ///     Gets the reputation history table.
    /// </summary>
    public ITable<RepHistory> RepHistories
    {
        get
        {
            return this.GetTable<RepHistory>();
        }
    }

    /// <summary>
    ///     Gets the reputation configuration table.
    /// </summary>
    public ITable<RepConfig> RepConfigs
    {
        get
        {
            return this.GetTable<RepConfig>();
        }
    }

    /// <summary>
    ///     Gets the reputation channel configuration table.
    /// </summary>
    public ITable<RepChannelConfig> RepChannelConfigs
    {
        get
        {
            return this.GetTable<RepChannelConfig>();
        }
    }

    /// <summary>
    ///     Gets the reputation role rewards table.
    /// </summary>
    public ITable<RepRoleRewards> RepRoleRewards
    {
        get
        {
            return this.GetTable<RepRoleRewards>();
        }
    }

    /// <summary>
    ///     Gets the reputation user settings table.
    /// </summary>
    public ITable<RepUserSettings> RepUserSettings
    {
        get
        {
            return this.GetTable<RepUserSettings>();
        }
    }

    /// <summary>
    ///     Gets the reputation cooldowns table.
    /// </summary>
    public ITable<RepCooldowns> RepCooldowns
    {
        get
        {
            return this.GetTable<RepCooldowns>();
        }
    }

    /// <summary>
    ///     Gets the reputation badges table.
    /// </summary>
    public ITable<RepBadges> RepBadges
    {
        get
        {
            return this.GetTable<RepBadges>();
        }
    }

    /// <summary>
    ///     Gets the reputation reaction configurations table.
    /// </summary>
    public ITable<RepReactionConfig> RepReactionConfigs
    {
        get
        {
            return this.GetTable<RepReactionConfig>();
        }
    }

    /// <summary>
    ///     Gets the custom reputation types table.
    /// </summary>
    public ITable<RepCustomType> RepCustomTypes
    {
        get
        {
            return this.GetTable<RepCustomType>();
        }
    }

    /// <summary>
    ///     Gets the user custom reputation table.
    /// </summary>
    public ITable<UserCustomReputation> UserCustomReputations
    {
        get
        {
            return this.GetTable<UserCustomReputation>();
        }
    }

    /// <summary>
    ///     Gets the reputation command requirements table.
    /// </summary>
    public ITable<RepCommandRequirement> RepCommandRequirements
    {
        get
        {
            return this.GetTable<RepCommandRequirement>();
        }
    }

    /// <summary>
    ///     Gets the reputation events table.
    /// </summary>
    public ITable<RepEvent> RepEvents
    {
        get
        {
            return this.GetTable<RepEvent>();
        }
    }

    /// <summary>
    ///     Gets the reputation challenges table.
    /// </summary>
    public ITable<RepChallenge> RepChallenges
    {
        get
        {
            return this.GetTable<RepChallenge>();
        }
    }

    /// <summary>
    ///     Gets the reputation challenge progress table.
    /// </summary>
    public ITable<RepChallengeProgress> RepChallengeProgresses
    {
        get
        {
            return this.GetTable<RepChallengeProgress>();
        }
    }

    /// <summary>
    ///     Gets the reputation weighted votes table.
    /// </summary>
    public ITable<RepWeightedVote> RepWeightedVotes
    {
        get
        {
            return this.GetTable<RepWeightedVote>();
        }
    }

    /// <summary>
    ///     Gets the reputation weighted vote records table.
    /// </summary>
    public ITable<RepWeightedVoteRecord> RepWeightedVoteRecords
    {
        get
        {
            return this.GetTable<RepWeightedVoteRecord>();
        }
    }

    /// <summary>
    ///     Gets the reputation metrics table.
    /// </summary>
    public ITable<RepMetrics> RepMetrics
    {
        get
        {
            return this.GetTable<RepMetrics>();
        }
    }

    /// <summary>
    ///     Gets the reputation hourly activity table.
    /// </summary>
    public ITable<RepHourlyActivity> RepHourlyActivities
    {
        get
        {
            return this.GetTable<RepHourlyActivity>();
        }
    }

    /// <summary>
    ///     Gets the reputation channel metrics table.
    /// </summary>
    public ITable<RepChannelMetrics> RepChannelMetrics
    {
        get
        {
            return this.GetTable<RepChannelMetrics>();
        }
    }

    /// <summary>
    ///     Gets the counting channels table.
    /// </summary>
    public ITable<CountingChannel> CountingChannels => this.GetTable<CountingChannel>();

    /// <summary>
    ///     Gets the counting channel configurations table.
    /// </summary>
    public ITable<CountingChannelConfig> CountingChannelConfigs => this.GetTable<CountingChannelConfig>();

    /// <summary>
    ///     Gets the counting statistics table.
    /// </summary>
    public ITable<CountingStats> CountingStats => this.GetTable<CountingStats>();

    /// <summary>
    ///     Gets the counting milestones table.
    /// </summary>
    public ITable<CountingMilestones> CountingMilestones => this.GetTable<CountingMilestones>();

    /// <summary>
    ///     Gets the counting events table.
    /// </summary>
    public ITable<CountingEvents> CountingEvents => this.GetTable<CountingEvents>();

    /// <summary>
    ///     Gets the counting user bans table.
    /// </summary>
    public ITable<CountingUserBans> CountingUserBans
    {
        get
        {
            return this.GetTable<CountingUserBans>();
        }
    }

    /// <summary>
    ///     Gets the counting saves table.
    /// </summary>
    public ITable<CountingSaves> CountingSaves => this.GetTable<CountingSaves>();

    /// <summary>
    ///     Gets the counting leaderboard table.
    /// </summary>
    public ITable<CountingLeaderboard> CountingLeaderboard => this.GetTable<CountingLeaderboard>();

    /// <summary>
    ///     Gets the counting moderation defaults table.
    /// </summary>
    public ITable<CountingModerationDefaults> CountingModerationDefaults
    {
        get
        {
            return this.GetTable<CountingModerationDefaults>();
        }
    }

    /// <summary>
    ///     Gets the counting moderation config table.
    /// </summary>
    public ITable<CountingModerationConfig> CountingModerationConfig
    {
        get
        {
            return this.GetTable<CountingModerationConfig>();
        }
    }

    /// <summary>
    ///     Gets the counting user wrong counts table.
    /// </summary>
    public ITable<CountingUserWrongCounts> CountingUserWrongCounts
    {
        get
        {
            return this.GetTable<CountingUserWrongCounts>();
        }
    }

    /// <summary>
    ///     Gets the counting applied punishments table.
    /// </summary>
    public ITable<CountingAppliedPunishments> CountingAppliedPunishments
    {
        get
        {
            return this.GetTable<CountingAppliedPunishments>();
        }
    }

    /// <summary>
    ///     Gets the counting moderation punishments table.
    /// </summary>
    public ITable<CountingModerationPunishments> CountingModerationPunishments
    {
        get
        {
            return this.GetTable<CountingModerationPunishments>();
        }
    }

    /// <summary>
    ///     Gets the forms table.
    /// </summary>
    public ITable<Form> Forms
    {
        get
        {
            return this.GetTable<Form>();
        }
    }

    /// <summary>
    ///     Gets the form questions table.
    /// </summary>
    public ITable<FormQuestion> FormQuestions
    {
        get
        {
            return this.GetTable<FormQuestion>();
        }
    }

    /// <summary>
    ///     Gets the form question options table.
    /// </summary>
    public ITable<FormQuestionOption> FormQuestionOptions
    {
        get
        {
            return this.GetTable<FormQuestionOption>();
        }
    }

    /// <summary>
    ///     Gets the form responses table.
    /// </summary>
    public ITable<FormResponse> FormResponses
    {
        get
        {
            return this.GetTable<FormResponse>();
        }
    }

    /// <summary>
    ///     Gets the form answers table.
    /// </summary>
    public ITable<FormAnswer> FormAnswers
    {
        get
        {
            return this.GetTable<FormAnswer>();
        }
    }

    /// <summary>
    ///     Gets the saved form versions table.
    /// </summary>
    public ITable<FormVersion> FormVersions
    {
        get
        {
            return this.GetTable<FormVersion>();
        }
    }

    /// <summary>
    ///     Gets the form response revisions table.
    /// </summary>
    public ITable<FormResponseRevision> FormResponseRevisions
    {
        get
        {
            return this.GetTable<FormResponseRevision>();
        }
    }

    /// <summary>
    ///     Gets the partly filled form responses table.
    /// </summary>
    public ITable<FormResponseDraft> FormResponseDrafts
    {
        get
        {
            return this.GetTable<FormResponseDraft>();
        }
    }

    /// <summary>
    ///     Gets the table recording who began filling in each form.
    /// </summary>
    public ITable<FormStart> FormStarts
    {
        get
        {
            return this.GetTable<FormStart>();
        }
    }

    /// <summary>
    ///     Gets the form share links table.
    /// </summary>
    public ITable<FormShareLink> FormShareLinks
    {
        get
        {
            return this.GetTable<FormShareLink>();
        }
    }

    /// <summary>
    ///     Gets the form response workflows table.
    /// </summary>
    public ITable<FormResponseWorkflow> FormResponseWorkflows
    {
        get
        {
            return this.GetTable<FormResponseWorkflow>();
        }
    }

    /// <summary>
    ///     Gets the form question conditions table for advanced conditional logic.
    /// </summary>
    public ITable<FormQuestionCondition> FormQuestionConditions
    {
        get
        {
            return this.GetTable<FormQuestionCondition>();
        }
    }

    /// <summary>
    ///     Gets the Minecraft servers table.
    /// </summary>
    public ITable<MinecraftServer> MinecraftServers
    {
        get
        {
            return this.GetTable<MinecraftServer>();
        }
    }

    /// <summary>
    ///     Gets the Minecraft server snapshots table.
    /// </summary>
    public ITable<MinecraftServerSnapshot> MinecraftServerSnapshots
    {
        get
        {
            return this.GetTable<MinecraftServerSnapshot>();
        }
    }

    /// <summary>
    ///     Gets the stat channels table.
    /// </summary>
    public ITable<StatChannel> StatChannels
    {
        get
        {
            return this.GetTable<StatChannel>();
        }
    }

    /// <summary>
    ///     Gets the guild wide stat channel defaults table.
    /// </summary>
    public ITable<StatChannelSetting> StatChannelSettings
    {
        get
        {
            return this.GetTable<StatChannelSetting>();
        }
    }

    /// <summary>
    ///     Gets the Twitch guild configurations table.
    /// </summary>
    public ITable<TwitchGuildConfig> TwitchGuildConfigs
    {
        get
        {
            return this.GetTable<TwitchGuildConfig>();
        }
    }

    /// <summary>
    ///     Gets the Twitch account links table.
    /// </summary>
    public ITable<TwitchAccountLink> TwitchAccountLinks
    {
        get
        {
            return this.GetTable<TwitchAccountLink>();
        }
    }

    /// <summary>
    ///     Gets the Twitch bot account authorization table.
    /// </summary>
    public ITable<TwitchBotAccount> TwitchBotAccounts
    {
        get
        {
            return this.GetTable<TwitchBotAccount>();
        }
    }

    /// <summary>
    ///     Gets the Twitch channel authorizations table.
    /// </summary>
    public ITable<TwitchChannelAuthorization> TwitchChannelAuthorizations
    {
        get
        {
            return this.GetTable<TwitchChannelAuthorization>();
        }
    }

    /// <summary>
    ///     Gets the Twitch EventSub subscriptions table.
    /// </summary>
    public ITable<TwitchEventSubSubscription> TwitchEventSubSubscriptions
    {
        get
        {
            return this.GetTable<TwitchEventSubSubscription>();
        }
    }

    /// <summary>
    ///     Gets the Twitch custom chat commands table.
    /// </summary>
    public ITable<TwitchCustomCommand> TwitchCustomCommands
    {
        get
        {
            return this.GetTable<TwitchCustomCommand>();
        }
    }

    /// <summary>
    ///     Gets the Twitch self-service account link codes table.
    /// </summary>
    public ITable<TwitchLinkCode> TwitchLinkCodes
    {
        get
        {
            return this.GetTable<TwitchLinkCode>();
        }
    }

    /// <summary>
    ///     Gets the Twitch counters table.
    /// </summary>
    public ITable<TwitchCounter> TwitchCounters
    {
        get
        {
            return this.GetTable<TwitchCounter>();
        }
    }

    /// <summary>
    ///     Gets the Twitch role sync mappings table.
    /// </summary>
    public ITable<TwitchRoleSyncMapping> TwitchRoleSyncMappings
    {
        get
        {
            return this.GetTable<TwitchRoleSyncMapping>();
        }
    }

    /// <summary>
    ///     Gets the Twitch channel point redemption actions table.
    /// </summary>
    public ITable<TwitchRedemptionAction> TwitchRedemptionActions
    {
        get
        {
            return this.GetTable<TwitchRedemptionAction>();
        }
    }

    /// <summary>
    ///     Gets the Twitch raid target suggestions table.
    /// </summary>
    public ITable<TwitchRaidTarget> TwitchRaidTargets
    {
        get
        {
            return this.GetTable<TwitchRaidTarget>();
        }
    }

    /// <summary>
    ///     Gets the Twitch EventSub processing history table.
    /// </summary>
    public ITable<TwitchEventHistory> TwitchEventHistory
    {
        get
        {
            return this.GetTable<TwitchEventHistory>();
        }
    }

    /// <summary>
    ///     Gets the Twitch repeating message timers table.
    /// </summary>
    public ITable<TwitchTimer> TwitchTimers
    {
        get
        {
            return this.GetTable<TwitchTimer>();
        }
    }

    /// <summary>
    ///     Gets the Twitch quotes table.
    /// </summary>
    public ITable<TwitchQuote> TwitchQuotes
    {
        get
        {
            return this.GetTable<TwitchQuote>();
        }
    }

    /// <summary>
    ///     Gets the Word of the Day configurations table.
    /// </summary>
    public ITable<WordOfTheDayConfig> WordOfTheDayConfigs => this.GetTable<WordOfTheDayConfig>();

    /// <summary>
    ///     Gets the Word of the Day custom words table.
    /// </summary>
    public ITable<WordOfTheDayWord> WordOfTheDayWords => this.GetTable<WordOfTheDayWord>();

    /// <summary>
    ///     Gets the Word of the Day history table.
    /// </summary>
    public ITable<WordOfTheDayHistory> WordOfTheDayHistories => this.GetTable<WordOfTheDayHistory>();

    /// <summary>
    ///     Gets the Word of the Day weekday and month schedule rules table.
    /// </summary>
    public ITable<WordOfTheDaySchedule> WordOfTheDaySchedules => this.GetTable<WordOfTheDaySchedule>();

    /// <summary>
    ///     Gets the role menus table: posted messages with a dropdown or buttons that give and take roles.
    /// </summary>
    public ITable<RoleMenu> RoleMenus => this.GetTable<RoleMenu>();

    /// <summary>
    ///     Gets the role menu options table: one role per option on a role menu.
    /// </summary>
    public ITable<RoleMenuOption> RoleMenuOptions => this.GetTable<RoleMenuOption>();

    /// <summary>
    ///     Gets the role menu temporary grants table: roles given by a menu that are taken back when they expire.
    /// </summary>
    public ITable<RoleMenuTempGrant> RoleMenuTempGrants => this.GetTable<RoleMenuTempGrant>();

    /// <summary>
    ///     Gets the role menu groups table: menus linked so members share one role or a maximum across them.
    /// </summary>
    public ITable<RoleMenuGroup> RoleMenuGroups => this.GetTable<RoleMenuGroup>();

    /// <summary>
    ///     Gets the role menu reverse states table: who has made the first pick on a reverse menu and so lost the role.
    /// </summary>
    public ITable<RoleMenuReverseState> RoleMenuReverseStates => this.GetTable<RoleMenuReverseState>();

    /// <summary>
    ///     Gets the achievement settings table: one row of achievement settings per server.
    /// </summary>
    public ITable<AchievementSetting> AchievementSettings => this.GetTable<AchievementSetting>();

    /// <summary>
    ///     Gets the achievement categories table: categories a server made for its own achievements.
    /// </summary>
    public ITable<AchievementCategory> AchievementCategories => this.GetTable<AchievementCategory>();

    /// <summary>
    ///     Gets the achievement icon uploads table: images a server uploaded to use as achievement icons.
    /// </summary>
    public ITable<AchievementIconUpload> AchievementIconUploads => this.GetTable<AchievementIconUpload>();

    /// <summary>
    ///     Gets the achievement card designs table: named card designs a server made in the designer.
    /// </summary>
    public ITable<AchievementCardDesign> AchievementCardDesigns => this.GetTable<AchievementCardDesign>();

    /// <summary>
    ///     Gets the custom achievements table: achievements a server made itself.
    /// </summary>
    public ITable<CustomAchievement> CustomAchievements => this.GetTable<CustomAchievement>();

    /// <summary>
    ///     Gets the achievement overrides table: a server's changes to built in achievements.
    /// </summary>
    public ITable<AchievementOverride> AchievementOverrides => this.GetTable<AchievementOverride>();

    /// <summary>
    ///     Gets the user achievements table: every unlocked achievement, with guild 0 for global ones.
    /// </summary>
    public ITable<UserAchievement> UserAchievements => this.GetTable<UserAchievement>();

    /// <summary>
    ///     Gets the achievement members table: totals, counters, and equipped badges per member.
    /// </summary>
    public ITable<AchievementMember> AchievementMembers => this.GetTable<AchievementMember>();

    /// <summary>
    ///     Gets the achievement emoji uses table: how often each member reacted with each emoji.
    /// </summary>
    public ITable<AchievementEmojiUse> AchievementEmojiUses => this.GetTable<AchievementEmojiUse>();

    /// <summary>
    ///     Gets the achievement user settings table: each user's achievement privacy and notification choices.
    /// </summary>
    public ITable<AchievementUserSetting> AchievementUserSettings => this.GetTable<AchievementUserSetting>();

    /// <summary>
    ///     Gets the AFK inbox table: messages left for AFK members until they read them.
    /// </summary>
    public ITable<AfkInboxMessage> AfkInbox => this.GetTable<AfkInboxMessage>();

    /// <summary>
    ///     Gets the AFK inbox blocks table: who each member stopped from leaving them AFK messages.
    /// </summary>
    public ITable<AfkInboxBlock> AfkInboxBlocks => this.GetTable<AfkInboxBlock>();

    /// <summary>
    ///     Gets the blackjack tables table: unfinished tables saved between steps.
    /// </summary>
    public ITable<BlackjackTableRow> BlackjackTables => this.GetTable<BlackjackTableRow>();

    /// <summary>
    ///     Gets the blackjack seats table: which table each seated member plays at.
    /// </summary>
    public ITable<BlackjackSeatRow> BlackjackSeats => this.GetTable<BlackjackSeatRow>();

    /// <summary>
    ///     Gets the achievement almost there table: members already told they are close to an achievement.
    /// </summary>
    public ITable<AchievementAlmostThere> AchievementAlmostThere => this.GetTable<AchievementAlmostThere>();

    /// <summary>
    ///     Gets the invite role settings table: one row per server saying how invite milestone roles are handed out.
    /// </summary>
    public ITable<InviteRoleSetting> InviteRoleSettings => this.GetTable<InviteRoleSetting>();

    /// <summary>
    ///     Gets the invite roles table: roles members earn at a number of net invites.
    /// </summary>
    public ITable<InviteRole> InviteRoles => this.GetTable<InviteRole>();

    /// <summary>
    ///     Gets the user rank card backgrounds table.
    /// </summary>
    public ITable<UserXpBackground> UserXpBackgrounds => this.GetTable<UserXpBackground>();

    /// <summary>
    ///     Gets the suggestion vote colours table.
    /// </summary>
    public ITable<SuggestionVoteColor> SuggestionVoteColors => this.GetTable<SuggestionVoteColor>();

    /// <summary>
    ///     Gets the daily dice rolls table.
    /// </summary>
    public ITable<DailyDiceRoll> DailyDiceRolls => this.GetTable<DailyDiceRoll>();

    /// <summary>
    ///     Gets the free game alert channels table.
    /// </summary>
    public ITable<FreeGameAlert> FreeGameAlerts => this.GetTable<FreeGameAlert>();

    /// <summary>
    ///     Gets the table of free games that were already announced.
    /// </summary>
    public ITable<FreeGameAnnounced> FreeGameAnnounced => this.GetTable<FreeGameAnnounced>();

    /// <summary>
    ///     Gets the verification gate settings table.
    /// </summary>
    public ITable<VerificationSetting> VerificationSettings => this.GetTable<VerificationSetting>();

    /// <summary>
    ///     Gets the table of channel overwrites as they were before the verification gate changed them.
    /// </summary>
    public ITable<VerificationPermissionBackup> VerificationPermissionBackups =>
        this.GetTable<VerificationPermissionBackup>();

    /// <summary>
    ///     Gets the welcome card settings table.
    /// </summary>
    public ITable<WelcomeCardSetting> WelcomeCardSettings => this.GetTable<WelcomeCardSetting>();

    /// <summary>
    ///     Gets the table of images guilds uploaded for welcome card designs.
    /// </summary>
    public ITable<WelcomeCardImage> WelcomeCardImages => this.GetTable<WelcomeCardImage>();

    /// <summary>
    ///     Gets the table of cards attached to member event messages.
    /// </summary>
    public ITable<MessageCard> MessageCards => this.GetTable<MessageCard>();

    /// <summary>
    ///     Gets the global list settings table.
    /// </summary>
    public ITable<GlobalListSetting> GlobalListSettings => this.GetTable<GlobalListSetting>();

    /// <summary>
    ///     Gets the global list category actions table.
    /// </summary>
    public ITable<GlobalListCategoryAction> GlobalListCategoryActions => this.GetTable<GlobalListCategoryAction>();

    /// <summary>
    ///     Gets the global list entries table.
    /// </summary>
    public ITable<GlobalListEntry> GlobalListEntries => this.GetTable<GlobalListEntry>();

    /// <summary>
    ///     Gets the global list reports table.
    /// </summary>
    public ITable<GlobalListReport> GlobalListReports => this.GetTable<GlobalListReport>();

    /// <summary>
    ///     Gets the global list evidence screenshots table.
    /// </summary>
    public ITable<GlobalListEvidenceImage> GlobalListEvidenceImages => this.GetTable<GlobalListEvidenceImage>();

    /// <summary>
    ///     Gets the global list votes table.
    /// </summary>
    public ITable<GlobalListVote> GlobalListVotes => this.GetTable<GlobalListVote>();

    /// <summary>
    ///     Gets the global list reviewers table.
    /// </summary>
    public ITable<GlobalListReviewer> GlobalListReviewers => this.GetTable<GlobalListReviewer>();

    /// <summary>
    ///     Gets the global list reporter standings table.
    /// </summary>
    public ITable<GlobalListStanding> GlobalListStandings => this.GetTable<GlobalListStanding>();

    /// <summary>
    ///     Gets the global list appeals table.
    /// </summary>
    public ITable<GlobalListAppeal> GlobalListAppeals => this.GetTable<GlobalListAppeal>();

    /// <summary>
    ///     Gets the role request settings table.
    /// </summary>
    public ITable<RoleRequestSetting> RoleRequestSettings => this.GetTable<RoleRequestSetting>();

    /// <summary>
    ///     Gets the role request keywords table.
    /// </summary>
    public ITable<RoleRequestKeyword> RoleRequestKeywords => this.GetTable<RoleRequestKeyword>();

    /// <summary>
    ///     Gets the table of members who opted out of AI lookups.
    /// </summary>
    public ITable<AiOptOut> AiOptOuts => this.GetTable<AiOptOut>();

    /// <summary>
    ///     Gets the table of warnings the AI assistant gave members.
    /// </summary>
    public ITable<AiWarning> AiWarnings => this.GetTable<AiWarning>();
}