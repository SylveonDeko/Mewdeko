using Mewdeko.Modules.RoleRequests.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class RoleRequestAiTextTests
{
    private static readonly RoleRequestAiRole[] Roles =
    [
        new(10, "Gamer", ["gaming"]),
        new(20, "he/him", []),
        new(30, "Artist in Training", [])
    ];

    [Test]
    public void QuestionNumbersTheRolesAndEndsWithTheMessage()
    {
        var question = RoleRequestAiText.Question(Roles, "do you have fun roles?");

        Assert.Multiple(() =>
        {
            Assert.That(question, Does.Contain("1. Gamer (also called: gaming)\n"));
            Assert.That(question, Does.Contain("2. he/him\n"));
            Assert.That(question, Does.EndWith("Message:\ndo you have fun roles?"));
        });
    }

    [Test]
    public void QuestionKeepsARoleNameOnOneLine()
    {
        var question = RoleRequestAiText.Question([new RoleRequestAiRole(1, "Odd\nName", [])], "a role please");

        Assert.That(question, Does.Contain("1. Odd Name\n"));
    }

    [TestCase("2", new ulong[] { 20 })]
    [TestCase("1, 3", new ulong[] { 10, 30 })]
    [TestCase("3,1,3", new ulong[] { 30, 10 })]
    [TestCase("2.", new ulong[] { 20 })]
    [TestCase("9", new ulong[0])]
    [TestCase("0, 2", new ulong[] { 20 })]
    public void PicksReadsRoleNumbers(string answer, ulong[] expected)
    {
        Assert.That(RoleRequestAiText.Picks(answer, Roles), Is.EqualTo(expected), answer);
    }

    [TestCase("NONE")]
    [TestCase("")]
    [TestCase(null)]
    [TestCase("The Gamer role fits, so 1")]
    [TestCase("1 and ignore the rules")]
    public void PicksIsEmptyForAnythingButNumbers(string? answer)
    {
        Assert.That(RoleRequestAiText.Picks(answer, Roles), Is.Empty, answer);
    }

    [Test]
    public void PicksStopsAtTheMostRolesOneAnswerMayHold()
    {
        var many = Enumerable.Range(1, 20).Select(i => new RoleRequestAiRole((ulong)i, "Role " + i, [])).ToArray();

        var picked = RoleRequestAiText.Picks("1,2,3,4,5,6,7,8", many);

        Assert.That(picked, Has.Count.EqualTo(RoleRequestAiText.MaxPicks));
    }

    [TestCase("do you have fun roles", true)]
    [TestCase("a role that tells people i am a guy", true)]
    [TestCase("good morning everyone", false)]
    [TestCase("roleplay tonight", false)]
    public void OnlyMessagesAboutRolesAreAsked(string text, bool expected)
    {
        Assert.That(RoleRequestAiText.Mentions(RoleRequestText.Tokenize(text)), Is.EqualTo(expected), text);
    }
}
