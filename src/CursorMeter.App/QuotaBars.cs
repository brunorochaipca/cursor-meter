using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CursorMeter.App;

/// <summary>
/// The two pool bars, or a status line while there are no quotas.
/// </summary>
internal sealed class QuotaBars : Control
{
    public static readonly IPen DefaultOutline = new Pen(Palette.Border);

    /// <summary>The font of the Windows 11 taskbar. Elsewhere, and before Windows 11, the default one.</summary>
    private static readonly Typeface TextFace = OperatingSystem.IsWindows()
        ? new Typeface("Segoe UI Variable Text, Segoe UI")
        : Typeface.Default;

    public QuotaBars()
    {
        // The text of the Windows 11 taskbar and of its islands is drawn with grayscale smoothing. Avalonia would
        // default to ClearType, whose coloured fringes stand out next to it.
        RenderOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
    }

    private UsageQuotas? _quotas;
    private string _status = MeterState.Loading.Status!;
    private BarStyle _style = BarStyle.Default;
    private IBrush _fill = Palette.Background;
    private IPen? _outline = DefaultOutline;
    private double _radius;
    private double _margin;
    private double _inset = 0.5;
    private bool _vertical;
    private IslandShape? _shape;
    private double _shapePadLeft;
    private double _shapePadRight;

    /// <summary>The outline of the box for a shape that is not a rounded rectangle, <paramref name="inset"/> in from its edge.</summary>
    private StreamGeometry ShapeGeometry(IslandShape shape, Rect box, double inset)
    {
        var corners = shape.Polygon(box.Width, box.Height);
        double sx = box.Width > 2 * inset ? (box.Width - (2 * inset)) / box.Width : 1;
        double sy = box.Height > 2 * inset ? (box.Height - (2 * inset)) / box.Height : 1;
        var centre = box.Center;
        Point At(ShapePoint p)
        {
            double x = box.X + p.X;
            double y = box.Y + p.Y;
            return new Point(centre.X + ((x - centre.X) * sx), centre.Y + ((y - centre.Y) * sy));
        }

        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(At(corners[0]), true);
        for (int i = 1; i < corners.Count; i++)
            context.LineTo(At(corners[i]));
        context.EndFigure(true);
        return geometry;
    }

    /// <summary>
    /// Sets the box behind the bars: <paramref name="margin"/> in from the control's edge, with
    /// the outline centred a further <paramref name="inset"/> inside the box.
    /// </summary>
    public void ShowFrame(IBrush fill, IPen? outline, double radius, double margin, double inset, IslandShape? shape = null)
    {
        _shape = shape;
        _fill = fill;
        _outline = outline;
        _radius = radius;
        _margin = margin;
        _inset = inset;
        InvalidateVisual();
    }

    /// <summary>
    /// True on a taskbar at the left or right of the screen. Each pool is then a ring with its
    /// name above and its percentage inside, so the meter fits a narrow taskbar.
    /// </summary>
    public bool Vertical
    {
        get => _vertical;
        set
        {
            if (_vertical == value)
                return;
            _vertical = value;
            InvalidateVisual();
        }
    }

    public void ApplyStyle(BarStyle style)
    {
        _style = style;
        InvalidateVisual();
    }

    public void ShowQuotas(UsageQuotas quotas)
    {
        _quotas = quotas;
        Glide(0, quotas.CursorModelsPercent);
        Glide(1, quotas.OtherModelsPercent);
        StartGlide();
        InvalidateVisual();
    }

    public void ShowStatus(string status)
    {
        _quotas = null;
        _status = status;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        var box = new Rect(size).Deflate(_margin);
        if (_shape is { } shape)
        {
            context.DrawGeometry(_fill, null, ShapeGeometry(shape, box, 0));
            if (_outline is not null)
                context.DrawGeometry(null, _outline, ShapeGeometry(shape, box, _inset));
        }
        else
        {
            context.DrawRectangle(_fill, null, box, _radius, _radius);
            if (_outline is not null)
            {
                double radius = Math.Max(0, _radius - _inset);
                context.DrawRectangle(null, _outline, box.Deflate(_inset), radius, radius);
            }
        }

        if (_quotas is null)
        {
            var status = Text(_status, _style.Muted, size.Width - 8, TextAlignment.Center, _vertical ? 4 : 1);
            context.DrawText(status, new Point(4, (size.Height - status.Height) / 2));
            return;
        }

        var rows = new List<(string Label, string Short, double Percent, IBrush Pool, int Index)>(2);
        if (_style.Pools != PoolView.OtherOnly)
            rows.Add(("Cursor Models", "Cursor", _quotas.CursorModelsPercent, _style.CursorPool, 0));
        if (_style.Pools != PoolView.CursorOnly)
            rows.Add(("Other Models", "Other", _quotas.OtherModelsPercent, _style.OtherPool, 1));
        // A slanted or chamfered island is narrower at some rows. Both rows keep the same margins, from the narrowest.
        _shapePadLeft = _shapePadRight = 0;
        if (_shape is { } edge && !_vertical && rows.Count > 0)
        {
            double band = Math.Max(12, (size.Height - 6) / rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                var inset = edge.InsetAt(3 + (i * band) + (band / 2) - box.Y, box.Height);
                _shapePadLeft = Math.Max(_shapePadLeft, inset.Left);
                _shapePadRight = Math.Max(_shapePadRight, inset.Right);
            }
        }

        for (int i = 0; i < rows.Count; i++)
        {
            double shown = _shown[rows[i].Index];
            if (_vertical)
                DrawRing(context, i, rows.Count, rows[i].Short, rows[i].Percent, rows[i].Pool, shown);
            else
                DrawRow(context, i, rows.Count, rows[i].Label, rows[i].Short, rows[i].Percent, rows[i].Pool, shown);
        }
    }

    // ---- smooth values ---------------------------------------------------------------------

    /// <summary>The usage each pool's bar is drawn at. It runs after the real value, so a new reading slides in.</summary>
    private readonly double[] _shown = [double.NaN, double.NaN];

    private readonly double[] _goal = [double.NaN, double.NaN];
    private readonly Stopwatch _glideClock = new();
    private DispatcherTimer? _glideTimer;
    private long _glideLast;

    /// <summary>Time in which a bar covers about two thirds of the way to a new value.</summary>
    private const double GlideMs = 140;

    private void Glide(int pool, double value)
    {
        _goal[pool] = value;
        if (double.IsNaN(value))
        {
            _shown[pool] = value;
            return;
        }

        // The first reading grows from empty. A reading that follows one with no number jumps there.
        if (double.IsNaN(_shown[pool]))
            _shown[pool] = 0;
    }

    private void StartGlide()
    {
        if (!Settled())
        {
            if (_glideTimer is { IsEnabled: true })
                return;
            _glideTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => OnGlideTick());
            _glideClock.Restart();
            _glideLast = 0;
            _glideTimer.Start();
        }
    }

    private bool Settled()
    {
        for (int i = 0; i < _shown.Length; i++)
        {
            if (!double.IsNaN(_goal[i]) && Math.Abs(_goal[i] - _shown[i]) > 0.05)
                return false;
        }

        return true;
    }

    private void OnGlideTick()
    {
        long now = _glideClock.ElapsedMilliseconds;
        double step = 1 - Math.Exp(-Math.Max(1, now - _glideLast) / GlideMs);
        _glideLast = now;
        for (int i = 0; i < _shown.Length; i++)
        {
            if (double.IsNaN(_goal[i]))
                continue;
            double gap = _goal[i] - _shown[i];
            _shown[i] = Math.Abs(gap) <= 0.05 ? _goal[i] : _shown[i] + (gap * step);
        }

        InvalidateVisual();
        if (Settled())
        {
            _glideTimer?.Stop();
            _glideClock.Stop();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _glideTimer?.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        StartGlide();
    }

    /// <summary>
    /// A pool on a narrow taskbar: its name above a ring that fills with the usage, the percentage
    /// in the middle of the ring.
    /// </summary>
    private void DrawRing(DrawingContext context, int index, int rows, string label, double used, IBrush poolColor, double shownUsed)
    {
        const double pad = 4;
        const double gap = 3;
        double stroke = _style.RingThickness;
        var width = Bounds.Width;
        var rowHeight = Math.Max(24, (Bounds.Height - 6) / rows);
        var y = 3 + (index * rowHeight);
        var (fill, textBrush) = Tone(used, poolColor);
        var percent = _style.ShowRemaining && !double.IsNaN(used) ? Math.Max(0, 100 - used) : used;

        var labelText = Text(label, textBrush, Math.Max(1, width - (2 * pad)), TextAlignment.Center);
        var diameter = Math.Clamp(Math.Min(width - (2 * pad), rowHeight - labelText.Height - gap - pad), 20, _style.RingDiameter);
        var top = y + Math.Max(0, (rowHeight - (labelText.Height + gap + diameter)) / 2);
        context.DrawText(labelText, new Point(pad, top));

        var center = new Point(width / 2, top + labelText.Height + gap + (diameter / 2));
        var radius = (diameter - stroke) / 2;
        context.DrawEllipse(null, new Pen(_style.Track, stroke), center, radius, radius);

        var share = QuotaText.BarFill(ShownPercent(used, shownUsed));
        if (share >= 0.999)
        {
            context.DrawEllipse(null, new Pen(fill, stroke), center, radius, radius);
        }
        else if (share > 0)
        {
            double end = (-90 + (360 * share)) * Math.PI / 180;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(center.X, center.Y - radius), false);
                ctx.ArcTo(
                    new Point(center.X + (radius * Math.Cos(end)), center.Y + (radius * Math.Sin(end))),
                    new Size(radius, radius),
                    0,
                    share > 0.5,
                    SweepDirection.Clockwise);
                ctx.EndFigure(false);
            }

            context.DrawGeometry(null, new Pen(fill, stroke, lineCap: PenLineCap.Round), geometry);
        }

        // The percentage must fit inside the ring, so it shrinks with it.
        var inside = Math.Max(1, diameter - (2 * stroke));
        var number = Text(QuotaText.Format(percent), textBrush, inside + 6, TextAlignment.Center, 1, Math.Min(_style.TextSize, inside / 3.2));
        context.DrawText(number, new Point(center.X - ((inside + 6) / 2), center.Y - (number.Height / 2)));
    }

    private (IBrush Fill, IBrush Text) Tone(double used, IBrush poolColor)
    {
        var tone = UsageQuotas.ToneOf(used, _style.WarnAt, _style.HotAt);
        var fill = tone switch
        {
            QuotaTone.Hot => _style.Hot,
            QuotaTone.Warn => _style.Warn,
            _ => poolColor,
        };
        return (fill, tone == QuotaTone.Hot && !_style.PlainText ? fill : _style.Text);
    }

    /// <summary>The percentage the bar is drawn at: the value on its way to the real one, or the real one itself.</summary>
    private double ShownPercent(double used, double shownUsed)
    {
        double value = double.IsNaN(used) || double.IsNaN(shownUsed) ? used : shownUsed;
        return _style.ShowRemaining && !double.IsNaN(value) ? Math.Max(0, 100 - value) : value;
    }

    private void DrawRow(DrawingContext context, int index, int rows, string label, string shortLabel, double used, IBrush poolColor, double shownUsed)
    {
        var width = Bounds.Width;
        var rowHeight = Math.Max(12, (Bounds.Height - 6) / rows);
        var y = 3 + (index * rowHeight);
        var tone = UsageQuotas.ToneOf(used, _style.WarnAt, _style.HotAt);
        var fill = tone switch
        {
            QuotaTone.Hot => _style.Hot,
            QuotaTone.Warn => _style.Warn,
            _ => poolColor,
        };
        var textBrush = tone == QuotaTone.Hot && !_style.PlainText ? fill : _style.Text;
        var percent = _style.ShowRemaining && !double.IsNaN(used) ? Math.Max(0, 100 - used) : used;

        // A narrow island gives up the long names so the bar keeps some length.
        bool narrow = width < 190;
        double labelWidth = narrow ? 46 : 92;
        double left = _style.Padding + _shapePadLeft;
        double right = Math.Max(0, _style.Padding - 2) + _shapePadRight;
        var labelText = Text(narrow ? shortLabel : label, textBrush, labelWidth, TextAlignment.Left);
        context.DrawText(labelText, new Point(left, y + ((rowHeight - labelText.Height) / 2)));

        double barX = left + labelWidth + 2;
        double thickness = _style.BarThickness;
        var barWidth = Math.Max(24, width - barX - right - 40);
        var barY = y + Math.Max(2, (rowHeight - thickness) / 2);
        context.FillRectangle(_style.Track, new Rect(barX, barY, barWidth, thickness));
        var filled = barWidth * QuotaText.BarFill(ShownPercent(used, shownUsed));
        if (filled > 0)
            context.FillRectangle(fill, new Rect(barX, barY, Math.Min(barWidth, filled), thickness));

        var percentText = Text(QuotaText.Format(percent), textBrush, 38, TextAlignment.Right);
        context.DrawText(percentText, new Point(width - right - 38, y + ((rowHeight - percentText.Height) / 2)));
    }
    private FormattedText Text(string text, IBrush brush, double maxWidth, TextAlignment alignment, int maxLines = 1, double? size = null)
        => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TextFace, size ?? _style.TextSize, brush)
        {
            MaxTextWidth = Math.Max(1, maxWidth),
            MaxLineCount = maxLines,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment,
        };
}
