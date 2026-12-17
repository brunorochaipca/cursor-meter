namespace CursorMeter;

/// <summary>A point of an island's edge: <paramref name="X"/> is the distance from the island's own left or right edge.</summary>
public readonly record struct ShapePoint(double X, double Y);

/// <summary>
/// The outline of a Start11 island that is not a plain rounded rectangle: its left and right edge as lines
/// from the top of the island to the bottom, in pixels. It does not depend on the width, so the bars can
/// take the shape of another island of the taskbar whatever width they have.
/// </summary>
public sealed class IslandShape : IEquatable<IslandShape>
{
    public IslandShape(int height, IReadOnlyList<ShapePoint> left, IReadOnlyList<ShapePoint> right)
    {
        Height = height;
        Left = left;
        Right = right;
    }

    /// <summary>Height of the island this shape was taken from, in pixels.</summary>
    public int Height { get; }

    /// <summary>The left edge from top to bottom. X is how far it sits in from the left side.</summary>
    public IReadOnlyList<ShapePoint> Left { get; }

    /// <summary>The right edge from top to bottom. X is how far it sits in from the right side.</summary>
    public IReadOnlyList<ShapePoint> Right { get; }

    /// <summary>
    /// The corners of the outline for an island of <paramref name="width"/> by <paramref name="height"/>, clockwise from
    /// the top left. The shape is stretched in height when the island is not as tall as the one it was taken from.
    /// </summary>
    public IReadOnlyList<ShapePoint> Polygon(double width, double height)
    {
        double scale = Height > 0 ? height / Height : 1;
        var corners = new List<ShapePoint>(Left.Count + Right.Count);
        foreach (var point in Left)
            corners.Add(new ShapePoint(point.X, point.Y * scale));
        for (int i = Right.Count - 1; i >= 0; i--)
            corners.Add(new ShapePoint(width - Right[i].X, Right[i].Y * scale));
        return corners;
    }

    /// <summary>
    /// How far the left and right edge sit in from the sides at <paramref name="y"/>, in an island of the given
    /// <paramref name="height"/>. Beyond the top and the bottom the nearest edge point counts.
    /// </summary>
    public (double Left, double Right) InsetAt(double y, double height)
    {
        double scale = Height > 0 ? height / Height : 1;
        return (Interpolate(Left, y, scale), Interpolate(Right, y, scale));
    }

    private static double Interpolate(IReadOnlyList<ShapePoint> edge, double y, double scale)
    {
        if (edge.Count == 0)
            return 0;
        if (y <= edge[0].Y * scale)
            return edge[0].X;
        for (int i = 1; i < edge.Count; i++)
        {
            double y0 = edge[i - 1].Y * scale;
            double y1 = edge[i].Y * scale;
            if (y <= y1)
                return y1 == y0 ? edge[i].X : edge[i - 1].X + ((edge[i].X - edge[i - 1].X) * (y - y0) / (y1 - y0));
        }

        return edge[^1].X;
    }

    public bool Equals(IslandShape? other) =>
        other is not null && Height == other.Height && Left.SequenceEqual(other.Left) && Right.SequenceEqual(other.Right);

    public override bool Equals(object? obj) => Equals(obj as IslandShape);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Height);
        foreach (var point in Left)
            hash.Add(point);
        foreach (var point in Right)
            hash.Add(point);
        return hash.ToHashCode();
    }
}
