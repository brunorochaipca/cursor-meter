using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace CursorMeter;

public sealed record WindhawkOutline(double Width, (double X, double Y) Start, (double X, double Y) End,
    IReadOnlyList<(string Color, double Offset)> Stops)
{
    internal static WindhawkOutline? Read(IReadOnlyDictionary<string, string> constants)
    {
        if (constants.GetValueOrDefault("IslandOutlineEnabled") != "1"
            || !Number(constants.GetValueOrDefault("IslandOutlineWidth"), out double width) || width <= 0
            || !constants.TryGetValue("IslandOutlineBrush", out var text))
            return null;

        if (IsColor(text))
            return new(width, default, default, [(text, 0)]);

        // Read only the brush data, never instantiate XAML from the registry.
        XElement brush;
        try
        {
            brush = XElement.Parse(text);
        }
        catch (XmlException)
        {
            return null;
        }

        if (brush.Name.LocalName == "SolidColorBrush" && (string?)brush.Attribute("Color") is { } color && IsColor(color))
            return new(width, default, default, [(color, 0)]);

        if (brush.Name.LocalName != "LinearGradientBrush"
            || Point((string?)brush.Attribute("StartPoint") ?? "0,0") is not { } start
            || Point((string?)brush.Attribute("EndPoint") ?? "1,1") is not { } end)
            return null;

        var stops = new List<(string, double)>();
        foreach (var stop in brush.Descendants().Where(e => e.Name.LocalName == "GradientStop"))
        {
            if ((string?)stop.Attribute("Color") is not { } hex || !IsColor(hex)
                || !Number((string?)stop.Attribute("Offset"), out double offset) || offset is < 0 or > 1)
                return null;
            stops.Add((hex, offset));
        }

        return stops.Count == 0 ? null : new(width, start, end, stops);
    }

    private static bool IsColor(string value) => value.Length is 7 or 9 && value[0] == '#'
        && value.Skip(1).All(Uri.IsHexDigit);

    private static bool Number(string? text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private static (double, double)? Point(string text) =>
        text.Split(',') is [var x, var y] && Number(x, out double px) && Number(y, out double py) ? (px, py) : null;
}
