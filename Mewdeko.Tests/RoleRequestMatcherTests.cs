using Mewdeko.Modules.RoleRequests.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class RoleRequestMatcherTests
{
    private const ulong Orange = 1;
    private const ulong DarkOrange = 2;
    private const ulong Blue = 3;
    private const ulong EventPings = 4;
    private const ulong SheHer = 5;
    private const ulong Gamers = 6;
    private const ulong Admin = 7;

    private static readonly RoleRequestMatcher Matcher = RoleRequestMatcher.Default;

    private static RoleNameIndex Index(params RoleCandidate[] extra)
    {
        List<RoleCandidate> roles =
        [
            new(Orange, "\U0001F34A Orange", [], true),
            new(DarkOrange, "Dark Orange Role", [], true),
            new(Blue, "Blue", ["sky blue"], true),
            new(EventPings, "Event Pings", ["event notifications"], true),
            new(SheHer, "she/her", [], true),
            new(Gamers, "Gamers", ["gaming"], true),
            new(Admin, "Admin", [], false)
        ];
        roles.AddRange(extra);
        return RoleNameIndex.Build(roles);
    }

    private static RoleRequestAnalysis? Analyze(string text, RoleNameIndex? index = null)
    {
        return Matcher.Analyze(text, index ?? Index());
    }

    private static void AssertRoles(string text, params ulong[] expected)
    {
        var result = Analyze(text);
        Assert.That(result, Is.Not.Null, $"'{text}' should be a request");
        Assert.That(result!.AllowedRoleIds, Is.EqualTo(expected), text);
    }

    [TestCase("how can I get the orange role")]
    [TestCase("How do I get the orange role?")]
    [TestCase("how do i get orange")]
    [TestCase("can I have the orange role please")]
    [TestCase("Can I get orange")]
    [TestCase("give me the orange role")]
    [TestCase("I want the orange role")]
    [TestCase("where do I get the orange role")]
    [TestCase("add me to orange")]
    [TestCase("HOW CAN I GET THE ORANGE ROLE")]
    [TestCase("how can i get the \U0001F34A orange role")]
    public void GetPhrasesFindTheRole(string text)
    {
        var result = Analyze(text);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Intent, Is.EqualTo(RoleRequestIntent.Get));
        Assert.That(result.AllowedRoleIds, Is.EqualTo(new[] { Orange }));
    }

    [TestCase("how do I remove the orange role")]
    [TestCase("how can i remove orange")]
    [TestCase("take away my orange role")]
    [TestCase("please take off the orange role")]
    [TestCase("remove my orange role")]
    [TestCase("I do not want the orange role")]
    [TestCase("I dont want the orange role")]
    [TestCase("I don't want the orange role")]
    [TestCase("how do I get rid of the orange role")]
    [TestCase("i want to remove the orange role")]
    public void RemovePhrasesFindTheRole(string text)
    {
        var result = Analyze(text);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Intent, Is.EqualTo(RoleRequestIntent.Remove));
        Assert.That(result.AllowedRoleIds, Is.EqualTo(new[] { Orange }));
    }

    [TestCase("how did he get the orange role")]
    [TestCase("he asked how do i get the orange role")]
    [TestCase("she wondered if i want the orange role")]
    [TestCase("they said can i have the orange role")]
    [TestCase("what a nice orange role")]
    [TestCase("the orange role is pretty")]
    [TestCase("orange")]
    [TestCase("hello everyone")]
    [TestCase("I want orange juice")]
    [TestCase("give me a minute")]
    public void NonRequestsAreIgnored(string text)
    {
        Assert.That(Analyze(text), Is.Null, text);
    }

    [Test]
    public void QuotedMessagesAreIgnored()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Analyze("> how do i get the orange role"), Is.Null);
            Assert.That(Analyze("`how do i get the orange role`"), Is.Null);
            Assert.That(Analyze("```\nhow do i get the orange role\n```"), Is.Null);
            Assert.That(Analyze("he typed \"how do i get the orange role\" earlier"), Is.Null);
            Assert.That(Analyze(">>> how do i get the orange role\nmore"), Is.Null);
        });
    }

    [Test]
    public void ShortQuotedRoleNameStillCounts()
    {
        AssertRoles("how do i get the \"orange\" role", Orange);
    }

    [Test]
    public void TooLongMessagesAreIgnored()
    {
        var text = "how do i get orange " + new string('x', RoleRequestMatcher.MaxMessageLength);

        Assert.That(Analyze(text), Is.Null);
    }

    [Test]
    public void SeveralRolesGiveOneAnalysis()
    {
        AssertRoles("how can I get orange and blue", Orange, Blue);
        AssertRoles("can i have orange, blue and gamers please", Orange, Blue, Gamers);
    }

    [Test]
    public void LongestMatchWins()
    {
        AssertRoles("how do i get the dark orange role", DarkOrange);
        AssertRoles("how do i get dark orange and orange", DarkOrange, Orange);
    }

    [Test]
    public void KeywordsMatchTheirRole()
    {
        AssertRoles("how do i get sky blue", Blue);
        AssertRoles("can i have the gaming role", Gamers);
        AssertRoles("how can i get event notifications", EventPings);
    }

    [Test]
    public void TrailingRoleWordIsOptional()
    {
        AssertRoles("how do i get orange", Orange);
        AssertRoles("how do i get orange role", Orange);
        AssertRoles("how do i get orange roles", Orange);
        AssertRoles("how do i get the dark orange", DarkOrange);
    }

    [Test]
    public void NamesNormalizePunctuationAndEmoji()
    {
        AssertRoles("can i have she her", SheHer);
        AssertRoles("can i have she/her", SheHer);
        AssertRoles("can i have event pings", EventPings);
    }

    [Test]
    public void PartialWordsDoNotMatch()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Analyze("how do i get oranges"), Is.Null);
            Assert.That(Analyze("how do i get bluebird"), Is.Null);
            Assert.That(Analyze("how do i get gamer"), Is.Null);
        });
    }

    [Test]
    public void AmbiguousNamesOfferEveryCandidate()
    {
        var index = Index(new RoleCandidate(100, "Orange", [], true));

        var result = Analyze("how do i get orange", index);

        Assert.That(result!.AllowedRoleIds, Is.EquivalentTo(new ulong[] { Orange, 100 }));
    }

    [Test]
    public void RolesThatAreNotAllowedAreReportedApart()
    {
        var result = Analyze("how do i get admin");

        Assert.Multiple(() =>
        {
            Assert.That(result!.AllowedRoleIds, Is.Empty);
            Assert.That(result.BlockedRoleIds, Is.EqualTo(new[] { Admin }));
        });
    }

    [Test]
    public void AnAllowedRoleBeatsABlockedOneWithTheSameName()
    {
        var index = Index(new RoleCandidate(101, "Orange", [], false));

        var result = Analyze("how do i get orange", index);

        Assert.Multiple(() =>
        {
            Assert.That(result!.AllowedRoleIds, Is.EqualTo(new[] { Orange }));
            Assert.That(result.BlockedRoleIds, Is.Empty);
        });
    }

    [Test]
    public void NamesFarFromThePhraseAreIgnored()
    {
        Assert.That(Analyze("give me a second to think about all of the things i said and then orange"), Is.Null);
    }

    [Test]
    public void ContractionsAndMissingApostrophesAreEquivalent()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RoleRequestText.Tokenize("don't"), Is.EqualTo(new[] { "do", "not" }));
            Assert.That(RoleRequestText.Tokenize("dont"), Is.EqualTo(new[] { "do", "not" }));
            Assert.That(RoleRequestText.Tokenize("Don’t"), Is.EqualTo(new[] { "do", "not" }));
            Assert.That(RoleRequestText.Tokenize("gimme"), Is.EqualTo(new[] { "give", "me" }));
        });
    }

    [Test]
    public void NormalizeStripsDecoration()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RoleRequestText.Normalize("\U0001F34A Orange \U0001F34A"), Is.EqualTo("orange"));
            Assert.That(RoleRequestText.Normalize("✨• Event-Pings •✨"), Is.EqualTo("event pings"));
            Assert.That(RoleRequestText.Normalize("<:wave:123456789> Hello :smile:"), Is.EqualTo("hello"));
            Assert.That(RoleRequestText.Normalize("She/Her"), Is.EqualTo("she her"));
            Assert.That(RoleRequestText.Normalize("  PS5   Players "), Is.EqualTo("ps5 players"));
            Assert.That(RoleRequestText.Normalize("Ｏｒａｎｇｅ"), Is.EqualTo("orange"));
            Assert.That(RoleRequestText.Normalize(null), Is.EqualTo(""));
        });
    }

    [Test]
    public void RolesThatAreOnlyFillerWordsAreNotIndexed()
    {
        var index = RoleNameIndex.Build([new RoleCandidate(1, "The", [], true), new RoleCandidate(2, "Role", [], true)]);

        Assert.That(index.PhraseCount, Is.Zero);
    }

    [Test]
    public void AnEmptyIndexMatchesNothing()
    {
        Assert.That(Matcher.Analyze("how do i get orange", RoleNameIndex.Empty), Is.Null);
    }

    [Test]
    public void IntentDetectionAloneDoesNotNeedAnIndex()
    {
        var request = Matcher.DetectIntent("how can i get something");

        Assert.Multiple(() =>
        {
            Assert.That(request, Is.Not.Null);
            Assert.That(request!.Intent, Is.EqualTo(RoleRequestIntent.Get));
            Assert.That(Matcher.DetectIntent("good morning everyone"), Is.Null);
        });
    }

    [Test]
    public void AnotherLanguageIsOneMoreSet()
    {
        var german = new RolePhraseSet("de", ["wie bekomme ich"], ["wie entferne ich"], ["er", "sie"], ["rolle"]);
        var matcher = new RoleRequestMatcher([RolePhrases.English, german]);
        var index = RoleNameIndex.Build([new RoleCandidate(9, "Orange", [], true)]);

        var result = matcher.Analyze("wie bekomme ich orange rolle", index);

        Assert.Multiple(() =>
        {
            Assert.That(result!.Intent, Is.EqualTo(RoleRequestIntent.Get));
            Assert.That(result.AllowedRoleIds, Is.EqualTo(new ulong[] { 9 }));
            Assert.That(matcher.Analyze("er fragt wie bekomme ich orange", index), Is.Null);
        });
    }
}
