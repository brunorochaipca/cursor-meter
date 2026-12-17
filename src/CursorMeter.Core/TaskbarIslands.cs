namespace CursorMeter;

/// <summary>How far one row of an island is cut in from the left and right edge of its bounds.</summary>
public readonly record struct RowSpan(int Left, int Right);

/// <summary>An island cut out of the taskbar, in the taskbar's own coordinates.</summary>
/// <param name="Corner">How far the top left corner cuts into each row, from the top edge down to where the edge is straight.</param>
/// <param name="Rows">How far each row is cut in from both edges of <paramref name="Bounds"/>, top to bottom. It tells every shape and slant apart.</param>
public sealed record TaskbarIsland(PxRect Bounds, IReadOnlyList<int> Corner, IReadOnlyList<RowSpan>? Rows = null);

/// <summary>
/// Start11's taskbar islands. The taskbar window keeps its full width, but a window region
/// cuts it into rounded islands, so the space beside them shows the desktop.
/// </summary>
public static class TaskbarIslands
{
    /// <summary>The islands in the rectangles of the taskbar's window region, left to right.</summary>
    public static IReadOnlyList<TaskbarIsland> FromRegion(IReadOnlyList<PxRect> rects)
    {
        var rows = rects.Where(rect => !rect.IsEmpty).ToList();
        if (rows.Count == 0)
            return [];

        // An island is every rectangle of the region that touches the next one: neighbouring rows that overlap
        // sideways. This holds for any shape, rounded, chamfered or slanted, where no single band is as wide
        // as the island.
        var group = Enumerable.Range(0, rows.Count).ToArray();
        int Find(int i)
        {
            while (group[i] != i)
                i = group[i] = group[group[i]];
            return i;
        }

        for (int a = 0; a < rows.Count; a++)
        {
            for (int b = a + 1; b < rows.Count; b++)
            {
                bool touching = rows[a].Top <= rows[b].Bottom && rows[b].Top <= rows[a].Bottom;
                bool overlapping = rows[a].Left < rows[b].Right && rows[b].Left < rows[a].Right;
                if (touching && overlapping)
                    group[Find(a)] = Find(b);
            }
        }

        var islands = new List<TaskbarIsland>();
        foreach (var own in Enumerable.Range(0, rows.Count).GroupBy(Find).Select(g => g.Select(i => rows[i]).ToList()))
        {
            int left = own.Min(rect => rect.Left);
            int right = own.Max(rect => rect.Right);
            int top = own.Min(rect => rect.Top);
            int bottom = own.Max(rect => rect.Bottom);
            var spans = new RowSpan[bottom - top];
            Array.Fill(spans, new RowSpan(right - left, right - left));
            foreach (var rect in own)
            {
                for (int y = rect.Top; y < rect.Bottom; y++)
                {
                    var now = spans[y - top];
                    spans[y - top] = new RowSpan(Math.Min(now.Left, rect.Left - left), Math.Min(now.Right, right - rect.Right));
                }
            }

            var corner = new List<int>();
            foreach (var span in spans)
            {
                if (span.Left == 0)
                    break;
                corner.Add(span.Left);
            }

            islands.Add(new TaskbarIsland(new PxRect(left, top, right, bottom), corner, spans));
        }

        return islands.OrderBy(island => island.Bounds.Left).ToList();
    }

    /// <summary>
    /// The outline of an island that is not a rectangle with rounded corners, such as the chamfered, leaf or
    /// ticket shapes and the slanted ones of Start11 3. Null when the island is a plain rounded rectangle,
    /// which is drawn from its radius.
    /// </summary>
    public static IslandShape? ShapeOf(TaskbarIsland island)
    {
        if (island.Rows is not { Count: > 0 } rows)
            return null;
        if (IsRounded(island.Corner, rows))
            return null;

        int height = rows.Count;
        List<ShapePoint> Edge(Func<RowSpan, int> inset)
        {
            var points = new List<ShapePoint> { new(inset(rows[0]), 0) };
            for (int y = 0; y < height; y++)
                points.Add(new ShapePoint(inset(rows[y]), y + 0.5));
            points.Add(new ShapePoint(inset(rows[^1]), height));
            return Simplify(points, ShapeTolerance);
        }

        return new IslandShape(height, Edge(row => row.Left), Edge(row => row.Right));
    }

    /// <summary>The edge of a region that differs from a straight line by less than this many pixels is a straight line.</summary>
    private const double ShapeTolerance = 0.8;

    /// <summary>A mirror image on both axes, with corners that follow a circle: what the rounded shape cuts.</summary>
    private static bool IsRounded(IReadOnlyList<int> corner, IReadOnlyList<RowSpan> rows)
    {
        for (int y = 0; y < rows.Count; y++)
        {
            if (rows[y].Left != rows[y].Right || rows[y] != rows[rows.Count - 1 - y])
                return false;
        }

        return corner.Count == 0 || CornerFit(corner).Error <= RoundedError;
    }

    /// <summary>Root mean square distance, in pixels, from the circle that the rounded corner may have.</summary>
    private const double RoundedError = 0.75;

    /// <summary>Douglas-Peucker: the points that keep the line within <paramref name="tolerance"/> of the original.</summary>
    private static List<ShapePoint> Simplify(List<ShapePoint> points, double tolerance)
    {
        var keep = new bool[points.Count];
        keep[0] = keep[^1] = true;
        var pending = new Stack<(int From, int To)>();
        pending.Push((0, points.Count - 1));
        while (pending.Count > 0)
        {
            var (from, to) = pending.Pop();
            double far = 0;
            int at = -1;
            for (int i = from + 1; i < to; i++)
            {
                double distance = Distance(points[i], points[from], points[to]);
                if (distance > far)
                {
                    far = distance;
                    at = i;
                }
            }

            if (at >= 0 && far > tolerance)
            {
                keep[at] = true;
                pending.Push((from, at));
                pending.Push((at, to));
            }
        }

        return points.Where((_, i) => keep[i]).ToList();
    }

    private static double Distance(ShapePoint p, ShapePoint a, ShapePoint b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double length = Math.Sqrt((dx * dx) + (dy * dy));
        return length == 0
            ? Math.Sqrt(((p.X - a.X) * (p.X - a.X)) + ((p.Y - a.Y) * (p.Y - a.Y)))
            : Math.Abs((dy * (p.X - a.X)) - (dx * (p.Y - a.Y))) / length;
    }

    /// <summary>
    /// The radius in pixels of the circle whose aliased corner cuts <paramref name="corner"/> into the rows.
    /// Start11 strokes its antialiased outline on that circle.
    /// </summary>
    public static double CornerRadius(IReadOnlyList<int> corner) => CornerFit(corner).Radius;

    /// <summary>The circle closest to <paramref name="corner"/>, and the root mean square distance of the corner from it.</summary>
    private static (double Radius, double Error) CornerFit(IReadOnlyList<int> corner)
    {
        if (corner.Count == 0)
            return (0, 0);

        double best = corner.Count;
        double bestError = double.MaxValue;
        for (double radius = corner.Count; radius <= (corner.Count * 4) + 8; radius += 0.25)
        {
            double error = 0;
            for (int row = 0; row <= corner.Count; row++)
            {
                double up = radius - row - 0.5;
                double cut = up > 0 ? radius - Math.Sqrt((radius * radius) - (up * up)) : 0;
                double actual = row < corner.Count ? corner[row] : 0;
                error += (cut - actual) * (cut - actual);
            }

            if (error < bestError)
            {
                bestError = error;
                best = radius;
            }
        }

        return (best, Math.Sqrt(bestError / (corner.Count + 1)));
    }

    /// <summary>
    /// True when the region is Start11's islands: at least two, the apps and the tray. The solid
    /// style is one rectangle and the rounded style is one rounded bar, so neither has islands to
    /// take a place beside. With the islands style chosen in Start11, one island is also right: when
    /// the apps island grows until it touches the tray island, Start11 merges them into one.
    /// </summary>
    public static bool AreIslands(IReadOnlyList<TaskbarIsland> islands, bool islandsStyle) =>
        islands.Count >= 2 || (islandsStyle && islands.Count == 1);

    /// <summary>
    /// The stretches of free taskbar the bars could take as one more island, left to right, in
    /// screen pixels: before the first island and between islands. Each is kept clear of its
    /// neighbours by the margin the last island has from the right edge. Where the alignment is
    /// left, the only one is between the apps and the tray island; with the buttons centred there
    /// is one beside the Start island and one beside the tray; with everything centred, the
    /// corner before the first island and a narrow one beside the tray.
    /// </summary>
    public static IReadOnlyList<TaskbarGap> Gaps(PxRect taskbar, IReadOnlyList<TaskbarIsland> islands)
    {
        if (islands.Count == 0)
            return [];

        int margin = Math.Max(0, taskbar.Width - islands[^1].Bounds.Right);
        int top = taskbar.Top + islands[0].Bounds.Top;
        int bottom = taskbar.Top + islands[0].Bounds.Bottom;
        var gaps = new List<TaskbarGap>();
        int left = taskbar.Left + margin;
        for (int i = 0; i < islands.Count; i++)
        {
            int right = taskbar.Left + islands[i].Bounds.Left - margin;
            if (right > left)
            {
                // The gap before the tray island stays put as apps come and go, so the bars hug the
                // tray there. Any other gap hugs the island before it, which is the one that stays.
                var anchor = i == islands.Count - 1 ? GapAnchor.Right : GapAnchor.Left;
                gaps.Add(new TaskbarGap(new PxRect(left, top, right, bottom), anchor));
            }

            left = taskbar.Left + islands[i].Bounds.Right + margin;
        }

        return gaps;
    }

    /// <summary>The widest free stretch, in pixels. Opening many windows narrows every stretch.</summary>
    public static int Room(PxRect taskbar, IReadOnlyList<TaskbarIsland> islands) =>
        Gaps(taskbar, islands).Select(gap => gap.Bounds.Width).DefaultIfEmpty(0).Max();

    /// <summary>
    /// A slot in screen pixels for the bars as one more island, as tall as the others. It takes the
    /// first free stretch that holds <paramref name="width"/>; failing that the widest one that is
    /// at least <paramref name="minWidth"/> wide, shrunk to fit. Empty when no stretch has room.
    /// </summary>
    public static PxRect BarsSlot(PxRect taskbar, IReadOnlyList<TaskbarIsland> islands, int width, int minWidth)
    {
        TaskbarGap? widest = null;
        foreach (var gap in Gaps(taskbar, islands))
        {
            if (gap.Bounds.Width < minWidth)
                continue;
            if (gap.Bounds.Width >= width)
                return Fit(gap, width);
            if (widest is null || gap.Bounds.Width > widest.Bounds.Width)
                widest = gap;
        }

        return widest is null ? default : Fit(widest, widest.Bounds.Width);
    }

    private static PxRect Fit(TaskbarGap gap, int width)
    {
        var bounds = gap.Bounds;
        return gap.Anchor == GapAnchor.Right
            ? new PxRect(bounds.Right - width, bounds.Top, bounds.Right, bounds.Bottom)
            : new PxRect(bounds.Left, bounds.Top, bounds.Left + width, bounds.Bottom);
    }
}

/// <summary>Which neighbour of a free stretch the bars stay next to.</summary>
public enum GapAnchor
{
    Left,
    Right,
}

/// <summary>A free stretch of the taskbar, in screen pixels.</summary>
public sealed record TaskbarGap(PxRect Bounds, GapAnchor Anchor);
