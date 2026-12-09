using DataModel;
using Mewdeko.Modules.RoleRequests.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class RoleRequestSupportTests
{
    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan by) => now += by;
    }

    private static readonly OnboardingPromptData Single = new(1, true,
    [
        new OnboardingOptionData(10, [100]),
        new OnboardingOptionData(11, [101, 102]),
        new OnboardingOptionData(12, [])
    ]);

    private static readonly OnboardingPromptData Multi = new(2, false,
    [
        new OnboardingOptionData(20, [200]),
        new OnboardingOptionData(21, [201])
    ]);

    [Test]
    public void GrantedRolesListsEveryOptionRole()
    {
        Assert.That(OnboardingRolePlanner.GrantedRoles([Single, Multi]),
            Is.EquivalentTo(new ulong[] { 100, 101, 102, 200, 201 }));
    }

    [Test]
    public void SingleSelectTakesTheOtherOptionsRoles()
    {
        var plan = OnboardingRolePlanner.PlanAdd([Single, Multi], 100, [101, 102, 201]);

        Assert.Multiple(() =>
        {
            Assert.That(plan!.ToAdd, Is.EqualTo(new ulong[] { 100 }));
            Assert.That(plan.ToRemove, Is.EquivalentTo(new ulong[] { 101, 102 }));
        });
    }

    [Test]
    public void SingleSelectOnlyTakesRolesTheMemberHolds()
    {
        var plan = OnboardingRolePlanner.PlanAdd([Single], 100, [102]);

        Assert.That(plan!.ToRemove, Is.EqualTo(new ulong[] { 102 }));
    }

    [Test]
    public void MultiSelectLeavesOtherRolesAlone()
    {
        var plan = OnboardingRolePlanner.PlanAdd([Multi], 200, [201]);

        Assert.Multiple(() =>
        {
            Assert.That(plan!.ToAdd, Is.EqualTo(new ulong[] { 200 }));
            Assert.That(plan.ToRemove, Is.Empty);
        });
    }

    [Test]
    public void RolesSharedBetweenOptionsAreKept()
    {
        var shared = new OnboardingPromptData(3, true,
        [
            new OnboardingOptionData(30, [300, 301]),
            new OnboardingOptionData(31, [301, 302])
        ]);

        var plan = OnboardingRolePlanner.PlanAdd([shared], 300, [301, 302]);

        Assert.That(plan!.ToRemove, Is.EqualTo(new ulong[] { 302 }));
    }

    [Test]
    public void RolesOnboardingDoesNotGrantHavePlanNull()
    {
        Assert.Multiple(() =>
        {
            Assert.That(OnboardingRolePlanner.PlanAdd([Single, Multi], 999, []), Is.Null);
            Assert.That(OnboardingRolePlanner.PlanRemove([Single, Multi], 999), Is.Null);
        });
    }

    [Test]
    public void RemovingTakesOnlyThatRole()
    {
        var plan = OnboardingRolePlanner.PlanRemove([Single], 101);

        Assert.Multiple(() =>
        {
            Assert.That(plan!.ToAdd, Is.Empty);
            Assert.That(plan.ToRemove, Is.EqualTo(new ulong[] { 101 }));
        });
    }

    [Test]
    public async Task OnboardingCacheFetchesOncePerLifetime()
    {
        var clock = new TestClock();
        var calls = 0;
        var cache = new OnboardingRoleCache(_ =>
        {
            calls++;
            return Task.FromResult<IReadOnlyList<OnboardingPromptData>>([Single]);
        }, clock, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));

        await cache.GetAsync(1);
        await cache.GetAsync(1);
        clock.Advance(TimeSpan.FromMinutes(4));
        await cache.GetAsync(1);
        Assert.That(calls, Is.EqualTo(1));

        clock.Advance(TimeSpan.FromMinutes(2));
        await cache.GetAsync(1);
        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public async Task OnboardingCacheIsPerGuild()
    {
        var calls = new List<ulong>();
        var cache = new OnboardingRoleCache(id =>
        {
            calls.Add(id);
            return Task.FromResult<IReadOnlyList<OnboardingPromptData>>([]);
        }, new TestClock(), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));

        await cache.GetAsync(1);
        await cache.GetAsync(2);
        await cache.GetAsync(1);

        Assert.That(calls, Is.EqualTo(new ulong[] { 1, 2 }));
    }

    [Test]
    public async Task OnboardingCacheRefreshesOnDemand()
    {
        var calls = 0;
        var cache = new OnboardingRoleCache(_ =>
        {
            calls++;
            return Task.FromResult<IReadOnlyList<OnboardingPromptData>>([]);
        }, new TestClock(), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));

        await cache.GetAsync(1);
        await cache.GetAsync(1, true);

        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public async Task AFailedFetchMeansNoRolesAndIsRetriedSooner()
    {
        var clock = new TestClock();
        var calls = 0;
        var cache = new OnboardingRoleCache(_ =>
        {
            calls++;
            throw new InvalidOperationException("no access");
        }, clock, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));

        var first = await cache.GetAsync(1);
        await cache.GetAsync(1);
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Empty);
            Assert.That(calls, Is.EqualTo(1));
        });

        clock.Advance(TimeSpan.FromSeconds(61));
        await cache.GetAsync(1);
        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public async Task ForgetDropsTheStoredResult()
    {
        var calls = 0;
        var cache = new OnboardingRoleCache(_ =>
        {
            calls++;
            return Task.FromResult<IReadOnlyList<OnboardingPromptData>>([]);
        }, new TestClock(), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));

        await cache.GetAsync(1);
        cache.Forget(1);
        await cache.GetAsync(1);

        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public void HeldRolesBecomeRemoveOffersAndMissingOnesAddOffers()
    {
        var offers = RoleOfferPlanner.Plan(RoleRequestIntent.Get, [1, 2], [2]);

        Assert.Multiple(() =>
        {
            Assert.That(offers[0], Is.EqualTo(new RoleOffer(1, false, false)));
            Assert.That(offers[1], Is.EqualTo(new RoleOffer(2, true, true)));
        });
    }

    [Test]
    public void RemoveRequestsFlipWhenTheMemberLacksTheRole()
    {
        var offers = RoleOfferPlanner.Plan(RoleRequestIntent.Remove, [1, 2], [1]);

        Assert.Multiple(() =>
        {
            Assert.That(offers[0], Is.EqualTo(new RoleOffer(1, true, false)));
            Assert.That(offers[1], Is.EqualTo(new RoleOffer(2, false, true)));
        });
    }

    [Test]
    public void OffersListEachRoleOnce()
    {
        Assert.That(RoleOfferPlanner.Plan(RoleRequestIntent.Get, [1, 1, 2], []), Has.Count.EqualTo(2));
    }

    [Test]
    public void ButtonIdsRoundTrip()
    {
        var expires = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);
        var id = RoleRequestIds.Button(true, 123456789012345678, 987654321098765432, expires);
        var parts = id.Split(':');

        var ok = RoleRequestIds.TryParseButton(parts[2], parts[3], parts[4], parts[5], out var offer, out var owner,
            out var at);

        Assert.Multiple(() =>
        {
            Assert.That(id, Has.Length.LessThanOrEqualTo(100));
            Assert.That(ok, Is.True);
            Assert.That(offer, Is.EqualTo(new RoleOffer(987654321098765432, true, false)));
            Assert.That(owner, Is.EqualTo(123456789012345678UL));
            Assert.That(at, Is.EqualTo(expires));
        });
    }

    [Test]
    public void SelectIdsAndValuesRoundTrip()
    {
        var expires = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);
        var parts = RoleRequestIds.Select(5, expires).Split(':');

        Assert.Multiple(() =>
        {
            Assert.That(RoleRequestIds.TryParseSelect(parts[2], parts[3], out var owner, out var at), Is.True);
            Assert.That(owner, Is.EqualTo(5UL));
            Assert.That(at, Is.EqualTo(expires));
            Assert.That(RoleRequestIds.TryParseValue(RoleRequestIds.Value(false, 77), out var offer), Is.True);
            Assert.That(offer, Is.EqualTo(new RoleOffer(77, false, false)));
        });
    }

    [TestCase("x", "1", "2", "3")]
    [TestCase("a", "nope", "2", "3")]
    [TestCase("a", "1", "-2", "3")]
    [TestCase("a", "1", "2", "")]
    public void BadButtonPartsAreRejected(string action, string user, string role, string expiry)
    {
        Assert.That(RoleRequestIds.TryParseButton(action, user, role, expiry, out _, out _, out _), Is.False);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("a")]
    [TestCase("a:b")]
    [TestCase("z:5")]
    [TestCase("a:5:6")]
    public void BadSelectValuesAreRejected(string? value)
    {
        Assert.That(RoleRequestIds.TryParseValue(value, out _), Is.False);
    }

    [Test]
    public void ClampKeepsEverythingInRange()
    {
        var setting = new RoleRequestSetting
        {
            CooldownSeconds = -5,
            ChannelCapPerMinute = 9999,
            BackoffThreshold = 500,
            BackoffWindowSeconds = 1,
            BackoffSeconds = 999999,
            MinMemberAgeMinutes = -1,
            DeleteAfterSeconds = 999999,
            ChannelIds = "5 5 abc 6",
            EmbedTitle = new string('t', 1000),
            EmbedDescription = "   ",
            EmbedColor = 0x7FFFFFFF
        };

        RoleRequestRules.Clamp(setting);

        Assert.Multiple(() =>
        {
            Assert.That(setting.CooldownSeconds, Is.Zero);
            Assert.That(setting.ChannelCapPerMinute, Is.EqualTo(60));
            Assert.That(setting.BackoffThreshold, Is.EqualTo(20));
            Assert.That(setting.BackoffWindowSeconds, Is.EqualTo(10));
            Assert.That(setting.BackoffSeconds, Is.EqualTo(86400));
            Assert.That(setting.MinMemberAgeMinutes, Is.Zero);
            Assert.That(setting.DeleteAfterSeconds, Is.EqualTo(3600));
            Assert.That(setting.ChannelIds, Is.EqualTo("5 6"));
            Assert.That(setting.EmbedTitle, Has.Length.EqualTo(RoleRequestRules.MaxTitleLength));
            Assert.That(setting.EmbedDescription, Is.Null);
            Assert.That(setting.EmbedColor, Is.EqualTo(0xFFFFFF));
        });
    }

    [Test]
    public void DefaultsAreOffAndSensible()
    {
        var setting = new RoleRequestSetting();

        Assert.Multiple(() =>
        {
            Assert.That(setting.Enabled, Is.False);
            Assert.That(setting.ReplyWhenNotAssignable, Is.False);
            Assert.That(setting.UseSelfAssignable && setting.UseRoleMenus && setting.UseReactionRoles &&
                        setting.UseOnboarding, Is.True);
            Assert.That(RoleRequestRules.LimitsOf(setting), Is.EqualTo(new RoleRequestLimits(30, 5, 3, 120, 600)));
            Assert.That(setting.DeleteAfterSeconds, Is.EqualTo(60));
        });
    }

    [Test]
    public void CloneCopiesEveryField()
    {
        var source = new RoleRequestSetting
        {
            Id = 3, GuildId = 4, Enabled = true, UseOnboarding = false, ChannelIds = "1 2", CooldownSeconds = 9,
            EmbedTitle = "t", EmbedDescription = "d", EmbedColor = 5, ReplyWhenNotAssignable = true
        };

        var copy = RoleRequestRules.Clone(source);

        Assert.Multiple(() =>
        {
            Assert.That(copy, Is.Not.SameAs(source));
            Assert.That(copy.Id, Is.EqualTo(3));
            Assert.That(copy.GuildId, Is.EqualTo(4UL));
            Assert.That(copy.Enabled, Is.True);
            Assert.That(copy.UseOnboarding, Is.False);
            Assert.That(copy.EmbedColor, Is.EqualTo(5));
            Assert.That(copy.EmbedTitle, Is.EqualTo("t"));
            Assert.That(copy.EmbedDescription, Is.EqualTo("d"));
            Assert.That(copy.CooldownSeconds, Is.EqualTo(9));
            Assert.That(copy.ChannelIds, Is.EqualTo("1 2"));
            Assert.That(copy.ReplyWhenNotAssignable, Is.True);
        });
    }

    [Test]
    public void KeywordsAreNormalizedUniqueAndLimited()
    {
        var cleaned = RoleRequestRules.CleanKeywords(["Event  Pings", "event-pings", "the", " ", null, new string('x', 80),
            "Don't Ping"]);

        Assert.That(cleaned, Is.EqualTo(new[] { "event pings", "do not ping" }));
    }

    [Test]
    public void KeywordsAreCappedPerRole()
    {
        var many = Enumerable.Range(0, 50).Select(i => $"keyword{i}");

        Assert.That(RoleRequestRules.CleanKeywords(many), Has.Count.EqualTo(RoleRequestRules.MaxKeywordsPerRole));
    }

    [Test]
    public void ChannelListsRoundTrip()
    {
        Assert.That(RoleRequestRules.ParseIds(RoleRequestRules.JoinIds([3, 4, 3, 5])), Is.EqualTo(new ulong[] { 3, 4, 5 }));
    }
}
