using Mewdeko.Modules.Help.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class JoinMessageChannelPickerTests
{
    [Test]
    public void UsesTheSystemChannelWhenTheBotCanPostThere()
    {
        var picked = JoinMessageChannelPicker.Pick(20, [new(10, 0, true), new(20, 5, true)]);

        Assert.That(picked, Is.EqualTo(20UL));
    }

    [Test]
    public void SkipsASystemChannelTheBotCannotPostIn()
    {
        var picked = JoinMessageChannelPicker.Pick(20, [new(30, 2, true), new(20, 1, false), new(10, 4, true)]);

        Assert.That(picked, Is.EqualTo(30UL));
    }

    [Test]
    public void UsesTheLowestPositionWithoutASystemChannel()
    {
        var picked = JoinMessageChannelPicker.Pick(null, [new(10, 3, true), new(20, 1, true), new(30, 2, true)]);

        Assert.That(picked, Is.EqualTo(20UL));
    }

    [Test]
    public void BreaksPositionTiesByTheLowerId()
    {
        var picked = JoinMessageChannelPicker.Pick(null, [new(20, 1, true), new(10, 1, true)]);

        Assert.That(picked, Is.EqualTo(10UL));
    }

    [Test]
    public void ReturnsNullWhenNoChannelIsUsable()
    {
        Assert.That(JoinMessageChannelPicker.Pick(20, [new(10, 0, false), new(20, 1, false)]), Is.Null);
        Assert.That(JoinMessageChannelPicker.Pick(null, []), Is.Null);
    }
}
