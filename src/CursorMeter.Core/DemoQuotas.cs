using System.Globalization;

namespace CursorMeter;

/// <summary>
/// Quotas made up for testing how the bars look, without a Cursor session. They come from a
/// <c>demo.txt</c> file in the data folder holding the usage of the two pools, for example
/// <c>18 60</c>. Deleting the file brings the real readings back.
/// </summary>
public static class DemoQuotas
{
    public const string FileName = "demo.txt";

    /// <summary>
    /// Reads "cursor other" (percentages, separated by spaces, commas or semicolons). A single number sets
    /// both pools. Returns null when the text holds no valid percentage.
    /// </summary>
    public static UsageQuotas? Parse(string? text, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var values = new List<double>(2);
        foreach (var part in text.Split([' ', ',', ';', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!double.TryParse(part.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                || double.IsNaN(value) || double.IsInfinity(value) || values.Count == 2)
                return null;
            values.Add(Math.Clamp(value, 0, 100));
        }

        if (values.Count == 0)
            return null;
        return new UsageQuotas(values[0], values.Count > 1 ? values[1] : values[0], now.AddDays(20));
    }
}
