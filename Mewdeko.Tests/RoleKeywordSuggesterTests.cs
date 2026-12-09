using Mewdeko.Modules.RoleRequests.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class RoleKeywordSuggesterTests
{
    [Test]
    public void StripsEmojiAndDecoration()
    {
        var suggestions = RoleKeywordSuggester.Suggest("✨ Night Owls ✨");

        Assert.That(suggestions[0], Is.EqualTo("night owls"));
    }

    [Test]
    public void OffersMeaningfulWordsAndLeavesOutFiller()
    {
        var suggestions = RoleKeywordSuggester.Suggest("Friends of the Garden");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions, Does.Contain("friends"));
            Assert.That(suggestions, Does.Contain("garden"));
            Assert.That(suggestions, Does.Not.Contain("the"));
            Assert.That(suggestions, Does.Not.Contain("of"));
        });
    }

    [Test]
    public void DropsATrailingRoleWord()
    {
        var suggestions = RoleKeywordSuggester.Suggest("Artists Role");

        Assert.That(suggestions[0], Is.EqualTo("artists"));
    }

    [Test]
    public void PronounSetsFoldTheSlash()
    {
        var suggestions = RoleKeywordSuggester.Suggest("she/her");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions[0], Is.EqualTo("she her"));
            Assert.That(suggestions, Does.Contain("she her pronouns"));
            Assert.That(suggestions, Does.Not.Contain("she"));
            Assert.That(suggestions, Does.Not.Contain("her"));
        });
    }

    [Test]
    public void PronounSetsOfThreeAreRecognized()
    {
        Assert.That(RoleKeywordSuggester.Suggest("he/they/it"), Does.Contain("he they it pronouns"));
    }

    [Test]
    public void PingRolesGetPingAndNotificationForms()
    {
        var suggestions = RoleKeywordSuggester.Suggest("Event Pings");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions, Does.Contain("event pings"));
            Assert.That(suggestions, Does.Contain("event notifications"));
            Assert.That(suggestions, Does.Contain("event"));
            Assert.That(suggestions, Does.Not.Contain("pings"));
        });
    }

    [Test]
    public void ColoursGetColourForms()
    {
        var suggestions = RoleKeywordSuggester.Suggest("Dark Orange");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions, Does.Contain("dark orange color"));
            Assert.That(suggestions, Does.Contain("dark orange colour"));
        });
    }

    [Test]
    public void GreyAndGrayAreSwapped()
    {
        Assert.That(RoleKeywordSuggester.Suggest("Grey"), Does.Contain("gray color"));
    }

    [Test]
    public void RegionsGetTheirAliases()
    {
        var suggestions = RoleKeywordSuggester.Suggest("Europe");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions, Does.Contain("eu"));
            Assert.That(suggestions, Does.Contain("european"));
            Assert.That(suggestions, Does.Contain("europe region"));
        });
    }

    [Test]
    public void AbbreviatedRegionsFindTheFullName()
    {
        Assert.That(RoleKeywordSuggester.Suggest("NA East"), Does.Contain("north america"));
    }

    [Test]
    public void PlatformsGetTheirAliases()
    {
        var suggestions = RoleKeywordSuggester.Suggest("PlayStation");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions, Does.Contain("ps5"));
            Assert.That(suggestions, Does.Contain("psn"));
            Assert.That(suggestions, Does.Contain("playstation players"));
        });
    }

    [TestCase("Gamers", "gamer")]
    [TestCase("Gamer", "gamers")]
    [TestCase("Party", "parties")]
    [TestCase("Parties", "party")]
    [TestCase("Box", "boxes")]
    [TestCase("Boxes", "box")]
    [TestCase("Wolves", "wolf")]
    public void PluralAndSingularFormsAreOffered(string name, string expected)
    {
        Assert.That(RoleKeywordSuggester.Suggest(name), Does.Contain(expected));
    }

    [Test]
    public void LastWordOfAPhraseIsSwapped()
    {
        Assert.That(RoleKeywordSuggester.Suggest("Book Club Members"), Does.Contain("book club member"));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("✨✨")]
    [TestCase("The")]
    [TestCase("Role")]
    public void NothingUsefulGivesNoSuggestions(string name)
    {
        Assert.That(RoleKeywordSuggester.Suggest(name), Is.Empty);
    }

    [Test]
    public void SuggestionsAreUniqueLowercaseAndCapped()
    {
        var suggestions = RoleKeywordSuggester.Suggest("Europe Event Pings Orange PlayStation Gamers Parties");

        Assert.Multiple(() =>
        {
            Assert.That(suggestions, Has.Count.LessThanOrEqualTo(RoleKeywordSuggester.MaxSuggestions));
            Assert.That(suggestions, Is.Unique);
            Assert.That(suggestions.All(x => x == x.ToLowerInvariant() && x.Length <= 40), Is.True);
        });
    }

    [Test]
    public void SuggestionsAreOnlyProposals()
    {
        var index = RoleNameIndex.Build([new RoleCandidate(1, "Event Pings", [], true)]);

        _ = RoleKeywordSuggester.Suggest("Event Pings");

        Assert.That(RoleRequestMatcher.Default.Analyze("can i have event notifications", index), Is.Null);
    }

    [Test]
    public void AcceptedSuggestionsMatchTheRole()
    {
        var accepted = RoleKeywordSuggester.Suggest("Event Pings").Where(x => x == "event notifications").ToList();
        var index = RoleNameIndex.Build([new RoleCandidate(1, "Event Pings", accepted, true)]);

        var result = RoleRequestMatcher.Default.Analyze("can i have event notifications", index);

        Assert.That(result!.AllowedRoleIds, Is.EqualTo(new ulong[] { 1 }));
    }
}
