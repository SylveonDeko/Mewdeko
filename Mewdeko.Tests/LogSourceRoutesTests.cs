using Mewdeko.Modules.Administration.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class LogSourceRoutesTests
{
    private const ulong Channel = 10;
    private const ulong Parent = 20;
    private const ulong Category = 30;
    private const ulong ChannelLog = 100;
    private const ulong ParentLog = 200;
    private const ulong CategoryLog = 300;

    [Test]
    public void NoRoutesGivesNothing()
    {
        Assert.That(LogSourceRoutes.Resolve(null, Channel, Parent, Category), Is.Null);
        Assert.That(LogSourceRoutes.Resolve(new Dictionary<ulong, ulong>(), Channel, Parent, Category), Is.Null);
    }

    [Test]
    public void ChannelRouteWinsOverParentAndCategory()
    {
        var routes = new Dictionary<ulong, ulong>
        {
            [Channel] = ChannelLog, [Parent] = ParentLog, [Category] = CategoryLog
        };

        Assert.That(LogSourceRoutes.Resolve(routes, Channel, Parent, Category), Is.EqualTo(ChannelLog));
    }

    [Test]
    public void ThreadFollowsItsParentBeforeTheCategory()
    {
        var routes = new Dictionary<ulong, ulong>
        {
            [Parent] = ParentLog, [Category] = CategoryLog
        };

        Assert.That(LogSourceRoutes.Resolve(routes, Channel, Parent, Category), Is.EqualTo(ParentLog));
    }

    [Test]
    public void ChannelFollowsItsCategory()
    {
        var routes = new Dictionary<ulong, ulong>
        {
            [Category] = CategoryLog
        };

        Assert.That(LogSourceRoutes.Resolve(routes, Channel, null, Category), Is.EqualTo(CategoryLog));
    }

    [Test]
    public void UnroutedChannelGivesNothing()
    {
        var routes = new Dictionary<ulong, ulong>
        {
            [999] = ChannelLog
        };

        Assert.That(LogSourceRoutes.Resolve(routes, Channel, Parent, Category), Is.Null);
        Assert.That(LogSourceRoutes.Resolve(routes, Channel, null, null), Is.Null);
    }
}
