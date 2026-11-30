using Mewdeko.Modules.UserProfile.Common;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class BirthdayDateParserTests
{
    [TestCase("06-24-2000", 2000, 6, 24)]
    [TestCase("24-06-2000", 2000, 6, 24)]
    [TestCase("24/06/2000", 2000, 6, 24)]
    [TestCase("2011-06-24", 2011, 6, 24)]
    [TestCase("10.17.2000", 2000, 10, 17)]
    [TestCase("6 24 99", 1999, 6, 24)]
    [TestCase("June 24 2000", 2000, 6, 24)]
    public void ReadsFullDates(string input, int year, int month, int day)
    {
        Assert.That(BirthdayDateParser.TryParse(input, out var date), Is.True);
        Assert.That(date, Is.EqualTo(new DateTime(year, month, day)));
    }

    [TestCase("06-24", 6, 24)]
    [TestCase("25/01", 1, 25)]
    [TestCase("4 7", 4, 7)]
    [TestCase("02-29", 2, 29)]
    public void ReadsDatesWithoutAYear(string input, int month, int day)
    {
        Assert.That(BirthdayDateParser.TryParse(input, out var date), Is.True);
        Assert.That((date.Month, date.Day), Is.EqualTo((month, day)));
    }

    [TestCase("Month-Day-Year")]
    [TestCase("4747")]
    [TestCase("13-13-2000")]
    [TestCase("02-30-2000")]
    [TestCase("")]
    public void RejectsWhatIsNotADate(string input)
    {
        Assert.That(BirthdayDateParser.TryParse(input, out _), Is.False);
    }
}
