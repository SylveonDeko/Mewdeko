using System.Globalization;

namespace Mewdeko.Modules.UserProfile.Common;

/// <summary>
///     Reads a birthday typed as month and day, day and month, or with the year first.
/// </summary>
public static class BirthdayDateParser
{
    private static readonly char[] Separators = ['-', '/', '.', ' '];

    /// <summary>
    ///     Tries to read a birthday from what a member typed.
    /// </summary>
    /// <param name="input">The typed date, such as 06-24-2000, 24/06/2000, 2000-06-24 or 06-24.</param>
    /// <param name="date">The birthday that was read.</param>
    /// <returns>True when the input is a real date.</returns>
    public static bool TryParse(string? input, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var parts = input.Trim().Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var numbers = new int[parts.Length];
        var numeric = parts.Length is 2 or 3;
        for (var i = 0; numeric && i < parts.Length; i++)
            numeric = int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]);

        if (!numeric)
            return DateTime.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        if (parts.Length == 3 && parts[0].Length == 4)
            return TryBuild(numbers[0], numbers[1], numbers[2], out date);

        var month = numbers[0];
        var day = numbers[1];
        if (month > 12)
            (month, day) = (day, month);

        if (parts.Length == 2)
            return TryBuild(DateTime.UtcNow.Year, month, day, out date) || TryBuild(2000, month, day, out date);

        var year = numbers[2];
        if (parts[2].Length <= 2)
            year += year > DateTime.UtcNow.Year % 100 ? 1900 : 2000;

        return TryBuild(year, month, day, out date);
    }

    private static bool TryBuild(int year, int month, int day, out DateTime date)
    {
        date = default;
        if (year is < 1900 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            return false;

        date = new DateTime(year, month, day);
        return true;
    }
}
