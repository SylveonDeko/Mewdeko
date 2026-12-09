using Mewdeko.Modules.RoleRequests.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class RoleRequestLimiterTests
{
    private const ulong Guild = 1;
    private const ulong Channel = 10;
    private const ulong Member = 100;

    private static readonly RoleRequestLimits Defaults = new(30, 5, 3, 120, 600);

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan by) => now += by;
    }

    private static (RoleRequestLimiter Limiter, TestClock Clock) Create(int maxMembers = 20000, int maxChannels = 5000)
    {
        var clock = new TestClock();
        return (new RoleRequestLimiter(clock, maxMembers, maxChannels), clock);
    }

    [Test]
    public void FirstRequestIsAllowed()
    {
        var (limiter, _) = Create();

        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void CooldownHoldsBackTheNextRequestUntilItPasses()
    {
        var (limiter, clock) = Create();
        limiter.TryAcquire(Guild, Channel, Member, Defaults);

        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Cooldown));

        clock.Advance(TimeSpan.FromSeconds(121));
        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void ZeroCooldownNeverHoldsBack()
    {
        var (limiter, _) = Create();
        var limits = Defaults with { CooldownSeconds = 0, BackoffThreshold = 0, ChannelCapPerMinute = 0 };

        for (var i = 0; i < 20; i++)
            Assert.That(limiter.TryAcquire(Guild, Channel, Member, limits), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void CooldownIsPerMember()
    {
        var (limiter, _) = Create();
        limiter.TryAcquire(Guild, Channel, Member, Defaults);

        Assert.That(limiter.TryAcquire(Guild, Channel, Member + 1, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void CooldownIsPerGuild()
    {
        var (limiter, _) = Create();
        limiter.TryAcquire(Guild, Channel, Member, Defaults);

        Assert.That(limiter.TryAcquire(Guild + 1, Channel + 1, Member, Defaults),
            Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void ChannelCapStopsRepliesForTheRestOfTheMinute()
    {
        var (limiter, clock) = Create();
        var limits = Defaults with { CooldownSeconds = 0, BackoffThreshold = 0, ChannelCapPerMinute = 3 };

        for (ulong user = 0; user < 3; user++)
            Assert.That(limiter.TryAcquire(Guild, Channel, user, limits), Is.EqualTo(RoleRequestVerdict.Allowed));

        Assert.That(limiter.TryAcquire(Guild, Channel, 50, limits), Is.EqualTo(RoleRequestVerdict.ChannelBusy));
        Assert.That(limiter.TryAcquire(Guild, Channel + 1, 51, limits), Is.EqualTo(RoleRequestVerdict.Allowed));

        clock.Advance(TimeSpan.FromSeconds(61));
        Assert.That(limiter.TryAcquire(Guild, Channel, 52, limits), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void RefusedRequestsDoNotUseUpTheChannelCap()
    {
        var (limiter, _) = Create();
        var limits = Defaults with { BackoffThreshold = 0, ChannelCapPerMinute = 2 };

        limiter.TryAcquire(Guild, Channel, Member, limits);
        for (var i = 0; i < 5; i++)
            limiter.TryAcquire(Guild, Channel, Member, limits);

        Assert.That(limiter.TryAcquire(Guild, Channel, Member + 1, limits), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void RepeatedRequestsPutAMemberInBackoff()
    {
        var (limiter, clock) = Create();

        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Cooldown));
        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.BackedOff));

        clock.Advance(TimeSpan.FromMinutes(5));
        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.BackedOff));

        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void RequestsOutsideTheWindowDoNotCountTowardBackoff()
    {
        var (limiter, clock) = Create();

        for (var i = 0; i < 6; i++)
        {
            Assert.That(limiter.TryAcquire(Guild, Channel, Member, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
            clock.Advance(TimeSpan.FromSeconds(121));
        }
    }

    [Test]
    public void BackoffOnlyAffectsThatMember()
    {
        var (limiter, _) = Create();
        for (var i = 0; i < 3; i++)
            limiter.TryAcquire(Guild, Channel, Member, Defaults);

        Assert.That(limiter.TryAcquire(Guild, Channel, Member + 1, Defaults), Is.EqualTo(RoleRequestVerdict.Allowed));
    }

    [Test]
    public void ZeroThresholdNeverBacksOff()
    {
        var (limiter, _) = Create();
        var limits = Defaults with { BackoffThreshold = 0 };

        for (var i = 0; i < 30; i++)
            Assert.That(limiter.TryAcquire(Guild, Channel, Member, limits),
                i == 0 ? Is.EqualTo(RoleRequestVerdict.Allowed) : Is.EqualTo(RoleRequestVerdict.Cooldown));
    }

    [Test]
    public void TrackedMembersStayBounded()
    {
        var (limiter, _) = Create(maxMembers: 100);

        for (ulong user = 0; user < 1000; user++)
            limiter.TryAcquire(Guild, Channel, user, Defaults);

        Assert.That(limiter.TrackedMembers, Is.LessThanOrEqualTo(100));
    }

    [Test]
    public void TrackedChannelsStayBounded()
    {
        var (limiter, _) = Create(maxChannels: 50);

        for (ulong channel = 0; channel < 500; channel++)
            limiter.TryAcquire(Guild, channel, channel, Defaults);

        Assert.That(limiter.TrackedChannels, Is.LessThanOrEqualTo(50));
    }

    [Test]
    public void IdleStateIsPrunedAfterItStopsMattering()
    {
        var (limiter, clock) = Create();
        for (ulong user = 0; user < 10; user++)
            limiter.TryAcquire(Guild, Channel, user, Defaults);

        clock.Advance(TimeSpan.FromHours(3));
        limiter.Prune();

        Assert.Multiple(() =>
        {
            Assert.That(limiter.TrackedMembers, Is.Zero);
            Assert.That(limiter.TrackedChannels, Is.Zero);
        });
    }

    [Test]
    public void MembersInBackoffAreKeptUntilItEnds()
    {
        var (limiter, clock) = Create();
        var limits = Defaults with { BackoffSeconds = 86400 };
        for (var i = 0; i < 3; i++)
            limiter.TryAcquire(Guild, Channel, Member, limits);

        clock.Advance(TimeSpan.FromHours(3));
        limiter.Prune();

        Assert.That(limiter.TryAcquire(Guild, Channel, Member, limits), Is.EqualTo(RoleRequestVerdict.BackedOff));
    }
}
