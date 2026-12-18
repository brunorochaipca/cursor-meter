using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Threading;

namespace CursorMeter.App.Windows;

/// <summary>
/// Keeps the bars on the primary taskbar, just left of the tray.
/// Windows 10 accepts them as a child of the taskbar. Windows 11 does not present that child:
/// at 100% the XAML surface covers it and nothing is drawn, while at 125% DPI hosting
/// happens to scale the same window into view. On Windows 11 the bars are a topmost
/// window in screen pixels, sized from the taskbar's own DPI. Opening Start moves the
/// taskbar into a higher band that covers that window. The bars stay in their slot: that
/// rectangle is cut out of the taskbar until the menu closes. A taskbar that already has
/// a region is left unchanged, and the bars step just outside instead. A taskbar button
/// click, or a taskbar replacement such as Start11, can also raise the taskbar above the
/// bars without moving it, so the order is checked on every placement and on a short timer.
/// When Start11 cuts the taskbar into islands, the bars become a fixed island of their own
/// on the left, where nothing covers them. When the apps island has grown over that room,
/// the bars float above the taskbar instead, in the same look but faded, and can be dragged
/// anywhere on screen or hidden.
/// </summary>
internal sealed class TaskbarEmbedder : IDisposable
{
    private const uint EventObjectCreate = 0x8000;
    private const uint EventObjectLocationChange = 0x800B;
    private const string XamlBridgeClass = "Windows.UI.Composition.DesktopWindowContentBridge";

    /// <summary>Extra room, at 96 DPI, that floating bars ask for before going back on the island.</summary>
    private const int FloatHysteresis = 16;

    /// <summary>True when this process has UIAccess, so its topmost windows sit above the raised taskbar.</summary>
    private static readonly bool UiAccessActive = OperatingSystem.IsWindows() && UiAccess.IsActive;

    private readonly WidgetWindow _widget;
    private readonly NativeMethods.WinEventDelegate _onTaskbarEvent;
    private readonly DispatcherTimer _settleTimer;
    private readonly DispatcherTimer _orderTimer;
    private readonly DispatcherTimer _fullscreenTimer;
    private IntPtr _taskbarHook;
    private uint _hookedThread;
    private int _delta;
    private int _settleRemaining;
    private bool _placeQueued;
    private bool _lifted;
    private bool _onIsland;
    private bool _windhawk;
    private bool _floating;
    private bool _holeOpen;
    private bool _regionOwnedElsewhere;
    private bool _fullscreen;
    private bool _autoHidden;
    private readonly HideLoopGuard _loopGuard = new();
    private readonly HideDebounce _hideDebounce = new();
    private bool _placedAutoHidden;
    private bool _glideNext;
    private readonly DispatcherTimer _glideTimer;
    private readonly Stopwatch _glideClock = new();
    private PxRect _glideFrom;
    private PxRect _glideTo;
    private bool _glideTopmost;
    private BarEdge _lastEdge = BarEdge.Bottom;
    private string? _lastProbe;
    private PxRect _holeSlot;
    private readonly RegionCutGuard _cutGuard = new();

    public TaskbarEmbedder(WidgetWindow widget)
    {
        _widget = widget;
        _delta = ReadDelta();
        _onTaskbarEvent = OnTaskbarEvent;
        _settleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _settleTimer.Tick += (_, _) => OnSettleTick();
        // A click on a taskbar button, or a taskbar replacement such as Start11, raises the
        // taskbar above the bars without moving it, so no taskbar event reports it.
        _orderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _orderTimer.Tick += (_, _) => OnOrderTick();
        // A full-screen window covers the taskbar and, being topmost, the bars as well. No window
        // event reports it, so Windows is asked on a short timer.
        _fullscreenTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _fullscreenTimer.Tick += (_, _) => OnFullscreenTick();
        _fullscreenTimer.Start();
        _glideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        _glideTimer.Tick += (_, _) => OnGlideTick();
        FloatingSettings.Changed += OnFloatingSettingsChanged;
        SettingsStore.Changed += OnSettingsChanged;
        // A new resolution or zoom, and the computer waking up, move the taskbar without a window event
        // the hook above is sure to see. The bars' window gets them as messages; the checks on the
        // timers stay as the last resort.
        _widget.EnvironmentChanged += OnEnvironmentChanged;
        WatchTaskbar();
    }

    private void OnEnvironmentChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Resettle);

    /// <summary>Places the bars now and again a few times, as Explorer takes a moment to lay the taskbar out.</summary>
    private void Resettle()
    {
        if (!_widget.IsAlive)
            return;
        WindhawkTheme.Refresh();
        WatchTaskbar();
        Place();
        _settleRemaining = 10;
        _settleTimer.Stop();
        _settleTimer.Start();
    }

    private void OnFloatingSettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            // Turning the floating bars on or off, or resetting their position, is a fresh start.
            ReleaseLatch("floating bars changed");
            Place();
        });

    private void OnSettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            OnFullscreenTick();
            // The taskbar the user chose and the Taskbar Island settings change where and how the bars sit.
            if (_widget.IsAlive && !_widget.IsDragging)
                Place();
        });

    /// <summary>
    /// True while a full-screen application is in front and the user wants the bars out of its way.
    /// Windows holds back notifications in the same states, so it is the call that tells a game or a
    /// full-screen video from a window that is only maximised.
    /// </summary>
    private static bool FullscreenAppActive() =>
        SettingsStore.Current.HideInFullscreen
        && NativeMethods.SHQueryUserNotificationState(out int state) == 0
        && state is 2 or 3;

    private void OnFullscreenTick()
    {
        if (!_widget.IsAlive)
            return;

        // The taskbar can hide or show without any window event, so it is read on this timer too.
        bool now = FullscreenAppActive();
        bool hiddenNow = !now && TaskbarAutoHiddenNow();
        // Start11 changes colour or style with no window event either; the bars copy them.
        bool start11Changed = Start11Changed() && !_widget.IsDragging;
        if (now == _fullscreen && hiddenNow == _autoHidden && !start11Changed)
            return;

        _fullscreen = now;
        Place();
    }

    private Start11Style? _start11Seen;
    private bool _maximisedSeen;
    private long _lastBackdropRead;
    private bool _taskbarWasShown;

    /// <summary>Whether the settings of Start11 changed since the last time they were read here.</summary>
    private bool Start11Changed()
    {
        if (SettingsStore.Current.Taskbar is not (null or TaskbarKind.Start11))
            return false;
        var now = Start11Theme.Read();
        // Start11 swaps colour when a window is maximised, which no window event of the taskbar reports.
        bool maximised = now?.MaxBackground is not null && MaximisedWindowOn(NativeMethods.FindWindow("Shell_TrayWnd", null));
        if (Equals(now, _start11Seen) && maximised == _maximisedSeen)
            return false;
        _start11Seen = now;
        _maximisedSeen = maximised;
        return true;
    }

    public bool Embedded { get; private set; }

    public void Attach()
    {
        WatchTaskbar();
        Place(allowReparent: true);
    }

    public void Place(bool allowReparent = false)
    {
        if (!_widget.IsAlive)
            return;

        if (_fullscreen)
        {
            _autoHidden = false;
            _placedAutoHidden = false;
            _hideDebounce.Reset();
            Mode("full-screen application in front, bars hidden");
            HoldHidden();
            return;
        }

        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var taskbarRect))
        {
            _autoHidden = false;
            _placedAutoHidden = false;
            _hideDebounce.Reset();
            DockFallback();
            return;
        }

        var taskbarPx = ToPx(taskbarRect);
        bool overlay = DrawOverTaskbar(taskbar);
        var monitor = MonitorOf(taskbar, taskbarRect);
        if (overlay)
            LogProbe(taskbar, taskbarPx, monitor);
        string? hiddenReason = overlay
            ? AutoHiddenReason(taskbar, taskbarPx, monitor)
            : TaskbarLayout.IsCollapsed(taskbarPx) ? "collapsed to a sliver" : null;
        _autoHidden = overlay && hiddenReason is not null;
        if (overlay)
        {
            TrackHideFlips(_autoHidden, $"{_delta} {Describe(taskbarPx)}");
            // Start11 counts the docked bars as a window over the taskbar and hides it, and shows it again
            // once they float away. While that goes on, the bars stay as they are when it is hidden.
            if (_loopGuard.Latched && hiddenReason is null)
                hiddenReason = "the taskbar kept hiding and showing as the bars moved";

            // Start11 dips the taskbar to almost invisible for a moment now and then. The bars leave it only
            // when it stays hidden, and look again shortly if it was only a dip.
            bool confirmed = _hideDebounce.Confirm(hiddenReason is not null, _placedAutoHidden, Environment.TickCount64)
                || _loopGuard.Latched;
            if (hiddenReason is not null && !confirmed)
            {
                _settleRemaining = 4;
                _settleTimer.Stop();
                _settleTimer.Start();
                return;
            }
        }

        if (hiddenReason is not null)
        {
            if (overlay)
            {
                PlaceAutoHidden(taskbar, taskbarPx, monitor, hiddenReason);
                return;
            }

            // A child is clipped by the shrunk taskbar, so it goes away with it.
            Mode("taskbar collapsed, bars hidden");
            return;
        }

        // Back from auto-hide: the bars glide back to where they dock.
        _glideNext = _placedAutoHidden;
        _placedAutoHidden = false;

        var tray = FindTray(taskbar);
        var trayPx = tray != IntPtr.Zero && NativeMethods.GetWindowRect(tray, out var found) ? ToPx(found) : default;
        var edge = TaskbarLayout.DetectEdge(taskbarPx, monitor);
        _lastEdge = edge;
        int dpi = DpiOf(taskbar);
        _widget.Vertical = TaskbarLayout.IsVertical(edge);
        var (width, height) = TaskbarLayout.FitSize(taskbarPx, edge, dpi);
        // The cut this app makes in the taskbar for Start looks like islands too, so it is not read.
        // The islands are Start11's: with another taskbar chosen there is no region to read.
        var kind = SettingsStore.Current.Taskbar;
        NoRoom? noRoom = null;
        bool useIsland = overlay && SettingsStore.Current.UseIsland;
        var island = useIsland && !_holeOpen && kind is null or TaskbarKind.Start11
            ? FindIsland(taskbar, taskbarPx, edge, dpi, _floating ? TaskbarLayout.Scale(FloatHysteresis, dpi) : 0, out noRoom)
            : null;
        PxRect windhawkSlot = default;
        var windhawkLook = useIsland && kind == TaskbarKind.Windhawk
            ? WindhawkIslandLook(taskbarPx, edge, dpi, out windhawkSlot)
            : null;
        _windhawk = windhawkLook is not null;
        _onIsland = island is not null;
        if (noRoom is not null)
        {
            PlaceFloating(taskbar, taskbarPx, monitor, edge, dpi, noRoom);
            return;
        }

        _floating = false;
        _widget.Floating = false;
        // Following Start11 without an island, the bars sit on its plain bar and take the text colour from it.
        // The Transparent theme draws no box either, so on a light taskbar its text must be dark too.
        bool plainOnLight = island is null && windhawkLook is null
            && SettingsStore.Current.Theme is BarTheme.Start11 or BarTheme.Transparent
            && (kind is null or TaskbarKind.Start11
                ? (Start11Theme.Read() ?? Start11Theme.Default).TaskbarOnLight
                : Start11Theme.Default.TaskbarOnLight);
        _widget.ShowIsland(island?.Look ?? windhawkLook, plainOnLight);
        if (island is { } onIsland)
        {
            ReleaseHole(taskbar);
            var look = onIsland.Look;
            Mode($"island, slot {Describe(onIsland.Slot)}, radius {look.Radius:0.#}, outline {look.OutlineWidth:0.##}px, dpi {dpi}");
            DockOver(onIsland.Slot, lifted: false);
            return;
        }

        string label = windhawkLook is null ? "no island" : "Windhawk island";
        PxRect screenSlot;
        if (windhawkLook is not null)
        {
            screenSlot = windhawkSlot;
        }
        else
        {
            int keepClear = KeepClearAlong(taskbar, taskbarPx, trayPx, edge);
            screenSlot = TaskbarLayout.Place(taskbarPx, trayPx, edge, _delta, width, height, keepClear);
        }
        if (screenSlot.IsEmpty)
        {
            Mode("no room on the taskbar, bars hidden");
            if (overlay)
                HoldHidden();
            return;
        }

        if (overlay)
        {
            if (TaskbarRaised(taskbar))
            {
                if (UiAccessActive)
                {
                    // With UIAccess the bars sit in ZBID_UIACCESS, above the raised taskbar in every
                    // state, so there is nothing to cut and no need to step aside.
                    ReleaseHole(taskbar);
                    Mode($"overlay above the raised taskbar (UIAccess), slot {Describe(screenSlot)}, dpi {dpi}");
                    DockOver(screenSlot, lifted: false);
                }
                else if (!_regionOwnedElsewhere && HoldInsideTaskbar(taskbar, taskbarPx, screenSlot))
                {
                    Mode($"overlay through the taskbar, {label}, slot {Describe(screenSlot)}, dpi {dpi}");
                    DockOver(screenSlot, lifted: false);
                    ArmLiftWatch(true);
                }
                else if (_regionOwnedElsewhere)
                {
                    // Start11 puts its own region back on the raised taskbar at once, so a cut only
                    // flickers, and behind the Start menu it shows the menu instead of the bars. The region
                    // is left alone and the bars stay where they are, covered, until the taskbar is back on
                    // the desktop. Experimental administrator mode (UIAccess) avoids this entirely.
                    _holeOpen = false;
                    _holeSlot = default;
                    Mode($"overlay on the raised taskbar, its region belongs to another program, slot {Describe(screenSlot)}, dpi {dpi}");
                    DockOver(screenSlot, lifted: false);
                }
                else
                {
                    ReleaseHole(taskbar);
                    var slot = TaskbarLayout.Beside(taskbarPx, screenSlot, edge, monitor);
                    Mode($"overlay beside the taskbar, {label}, slot {Describe(slot)}, dpi {dpi}");
                    DockOver(slot, lifted: true);
                }
            }
            else
            {
                ReleaseHole(taskbar);
                _cutGuard.Reset();
                Mode($"overlay on the taskbar, {label}, slot {Describe(screenSlot)}, dpi {dpi}");
                DockOver(screenSlot, lifted: false);
            }
        }
        else
        {
            Mode($"embedded in the taskbar, slot {Describe(screenSlot)}, dpi {dpi}");
            Embed(taskbar, taskbarPx, screenSlot, allowReparent);
        }
    }

    /// <summary>
    /// The taskbar is islands and the apps island leaves no room: the bars float above the taskbar
    /// in the same island look, faded until the pointer is over them, wherever the user drops them.
    /// </summary>
    private void PlaceFloating(IntPtr taskbar, PxRect taskbarPx, PxRect monitor, BarEdge edge, int dpi, NoRoom noRoom)
    {
        ReleaseHole(taskbar);
        _floating = true;
        _onIsland = false;
        _widget.Floating = true;
        _widget.ShowIsland(noRoom.Look);
        string reason = $"no room for the island ({noRoom.Room}px), radius {noRoom.Look.Radius:0.#}, dpi {dpi}";
        if (FloatingSettings.State.Hidden)
        {
            Mode($"floating above the taskbar, hidden by the user, {reason}");
            HoldHidden();
            return;
        }

        int margin = noRoom.Look.Margin;
        int width = TaskbarLayout.Scale(TaskbarLayout.PreferredWidth, dpi) + (2 * margin);
        int height = noRoom.Height + (2 * margin);
        var home = FloatingBars.DefaultSlot(
            taskbarPx, monitor, edge, noRoom.EdgeMargin - margin, width, height, TaskbarLayout.Scale(FloatingBars.Gap, dpi));
        var slot = FloatingBars.Resolve(FloatingSettings.State, home, Monitors());
        Mode($"floating above the taskbar, {reason}");
        DockOver(slot, lifted: false);
    }

    /// <summary>Feeds the loop guard and logs when it latches or lets go.</summary>
    private void TrackHideFlips(bool hiddenNow, string key)
    {
        switch (_loopGuard.Report(hiddenNow, key, Environment.TickCount64, _widget.IsDragging))
        {
            case HideLoopChange.Latched:
                AppLog.Info("Placement: the taskbar hides and shows as the bars move, the bars stay floating until moved");
                break;
            case HideLoopChange.Released:
                AppLog.Info("Placement: the bars may dock again (the bars or the taskbar moved)");
                break;
        }
    }

    private void ReleaseLatch(string why)
    {
        if (!_loopGuard.Latched)
        {
            _loopGuard.Release();
            return;
        }

        _loopGuard.Release();
        AppLog.Info($"Placement: the bars may dock again ({why})");
    }

    /// <summary>
    /// The taskbar is auto-hidden, by Windows or by Start11. With the floating bars on they stay in
    /// view, faded and draggable, against the screen edge where the taskbar rests. With them off the
    /// bars go away with the taskbar and come back when it shows again.
    /// </summary>
    private void PlaceAutoHidden(IntPtr taskbar, PxRect taskbarPx, PxRect monitor, string reason)
    {
        // Entering auto-hide from the taskbar: the bars glide to the floating place. Already there, a
        // new slot (a dragged place, a changed setting) is taken at once.
        _glideNext = !_placedAutoHidden;
        _placedAutoHidden = true;
        ReleaseHole(taskbar);
        int dpi = DpiOf(taskbar);
        // A hidden taskbar may keep its old rectangle, shrink to a sliver or lie off the screen. Only
        // a rectangle with nothing in it says nothing about the edge.
        var edge = taskbarPx.IsEmpty ? _lastEdge : TaskbarLayout.DetectEdge(taskbarPx, monitor);
        _widget.Vertical = TaskbarLayout.IsVertical(edge);
        _onIsland = false;
        _windhawk = false;
        _floating = true;
        _widget.Floating = true;
        _widget.ShowIsland(null);
        if (FloatingSettings.State.Hidden)
        {
            Mode($"taskbar auto-hidden ({reason}), floating bars are off, bars hidden");
            HoldHidden();
            return;
        }

        var (width, height) = TaskbarLayout.FitSize(taskbarPx, edge, dpi);
        // Start11 hides the taskbar and leaves its rectangle where it was. The bars then float just above
        // that rectangle, which is also where they float when the taskbar shows, so they never move onto
        // it. Windows shrinks or slides its taskbar away, and there the bars rest on the screen edge.
        var anchor = TaskbarLayout.IsOffScreen(taskbarPx, monitor) || TaskbarLayout.IsCollapsed(taskbarPx)
            ? TaskbarLayout.EdgeLine(monitor, edge)
            : taskbarPx;
        var home = FloatingBars.DefaultSlot(
            anchor,
            monitor,
            edge,
            TaskbarLayout.Scale(8, dpi),
            width,
            height,
            TaskbarLayout.Scale(FloatingBars.Gap, dpi));
        var slot = FloatingBars.Resolve(FloatingSettings.State, home, Monitors());
        Mode($"taskbar auto-hidden ({reason}), bars float at the screen edge, slot {Describe(slot)}, dpi {dpi}");
        DockOver(slot, lifted: false);
    }

    /// <summary>
    /// Why the taskbar counts as auto-hidden, or null when it is in view. Windows shrinks its taskbar to
    /// a sliver. Start11 has its own auto-hide, and which way it hides the window is not known, so
    /// every way is checked: hidden, cloaked, faded out, slid off the screen or cut to nothing.
    /// </summary>
    private static string? AutoHiddenReason(IntPtr taskbar, PxRect taskbarPx, PxRect monitor)
    {
        if (TaskbarLayout.IsCollapsed(taskbarPx))
            return "collapsed to a sliver";
        if (!NativeMethods.IsWindowVisible(taskbar))
            return "window hidden";
        if (IsCloaked(taskbar))
            return "window cloaked";
        if (LayerAlpha(taskbar) is { } alpha && alpha < FadedAlpha)
            return "window faded out";
        if (TaskbarLayout.IsOffScreen(taskbarPx, monitor))
            return "slid off the screen";
        if (RegionHidesTaskbar(taskbar))
            return "region cut to nothing";
        return null;
    }

    /// <summary>Opacity below which a layered taskbar counts as invisible.</summary>
    private const byte FadedAlpha = 16;

    private static bool IsCloaked(IntPtr window)
    {
        try
        {
            return NativeMethods.DwmGetWindowAttribute(window, DwmaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0;
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return false;
        }
    }

    private const int DwmaCloaked = 14;

    /// <summary>Whether an ordinary window is maximised on the monitor of <paramref name="taskbar"/>, which is when Start11 swaps to its maximised colour.</summary>
    private static bool MaximisedWindowOn(IntPtr taskbar)
    {
        var monitor = NativeMethods.MonitorFromWindow(taskbar, NativeMethods.MonitorDefaultToNearest);
        bool found = false;
        NativeMethods.EnumWindows((window, _) =>
        {
            if (!NativeMethods.IsWindowVisible(window) || NativeMethods.IsIconic(window) || !NativeMethods.IsZoomed(window)
                || (NativeMethods.GetWindowLong(window, NativeMethods.GwlExStyle) & NativeMethods.WsExToolWindow) != 0
                || IsCloaked(window)
                || NativeMethods.MonitorFromWindow(window, NativeMethods.MonitorDefaultToNearest) != monitor)
                return true;
            found = true;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>The opacity of a layered window, or null when it is not layered or has no opacity set.</summary>
    private static byte? LayerAlpha(IntPtr window)
    {
        int exStyle = NativeMethods.GetWindowLong(window, NativeMethods.GwlExStyle);
        if ((exStyle & NativeMethods.WsExLayered) == 0)
            return null;
        return NativeMethods.GetLayeredWindowAttributes(window, out _, out byte alpha, out uint flags) && (flags & LwaAlpha) != 0
            ? alpha
            : null;
    }

    private const uint LwaAlpha = 2;

    /// <summary>
    /// True when the taskbar has a region that leaves nothing, or a sliver, of it in view. A taskbar in a
    /// higher band, which is what opening Start does, is not read: there Start11 swaps regions as well.
    /// </summary>
    private static bool RegionHidesTaskbar(IntPtr taskbar)
    {
        if (TaskbarRaised(taskbar))
            return false;

        int kind = RegionKind(taskbar);
        if (kind == NullRegion)
            return true;
        if (kind < NativeMethods.SimpleRegion)
            return false;

        var rects = RegionRects(taskbar);
        if (rects.Count == 0)
            return false;
        int left = rects.Min(r => r.Left);
        int top = rects.Min(r => r.Top);
        int right = rects.Max(r => r.Right);
        int bottom = rects.Max(r => r.Bottom);
        return TaskbarLayout.IsCollapsed(new PxRect(left, top, right, bottom));
    }

    /// <summary>True when the taskbar is auto-hidden now. Polled, as a taskbar can hide without an event.</summary>
    private bool TaskbarAutoHiddenNow()
    {
        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var rect) || !DrawOverTaskbar(taskbar))
            return false;
        return AutoHiddenReason(taskbar, ToPx(rect), MonitorOf(taskbar, rect)) is not null;
    }

    /// <summary>
    /// Logs what the taskbar window looks like whenever one of the signals for auto-hide changes, so a
    /// way of hiding that is not recognised yet shows up in the log.
    /// </summary>
    private void LogProbe(IntPtr taskbar, PxRect taskbarPx, PxRect monitor)
    {
        string key = $"visible={NativeMethods.IsWindowVisible(taskbar)} cloaked={IsCloaked(taskbar)} "
            + $"alpha={(LayerAlpha(taskbar) is { } alpha ? alpha.ToString() : "-")} region={RegionKind(taskbar)} "
            + $"raised={TaskbarRaised(taskbar)} offscreen={TaskbarLayout.IsOffScreen(taskbarPx, monitor)} "
            + $"collapsed={TaskbarLayout.IsCollapsed(taskbarPx)}";
        if (key == _lastProbe)
            return;
        _lastProbe = key;
        AppLog.Info($"Placement: taskbar probe {key}; taskbar {Describe(taskbarPx)}, screen {Describe(monitor)}");
    }

    public void DragTo(int screenLeft, int screenTop)
    {
        if (_floating)
        {
            FloatingSettings.SetPosition(screenLeft, screenTop);
            Place();
            return;
        }

        // The Windhawk island has its place in the taskbar, set by the Taskbar Island settings.
        if (_onIsland || _windhawk)
            return;

        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var taskbarRect))
            return;

        var taskbarPx = ToPx(taskbarRect);
        var tray = FindTray(taskbar);
        var trayPx = tray != IntPtr.Zero && NativeMethods.GetWindowRect(tray, out var found) ? ToPx(found) : default;
        var edge = TaskbarLayout.DetectEdge(taskbarPx, MonitorOf(taskbar, taskbarRect));
        int dpi = DpiOf(taskbar);
        var (width, height) = TaskbarLayout.FitSize(taskbarPx, edge, dpi);
        var natural = TaskbarLayout.Place(taskbarPx, trayPx, edge, 0, width, height);
        bool vertical = edge is BarEdge.Left or BarEdge.Right;
        int wanted = vertical ? screenTop - natural.Top : screenLeft - natural.Left;

        // Dragging past the Start button, search box or Task View stops there, so the offset that is
        // saved never goes beyond it and the bars follow the pointer again as soon as it comes back.
        int keepClear = KeepClearAlong(taskbar, taskbarPx, trayPx, edge);
        if (keepClear != TaskbarLayout.NoLimit)
            wanted = Math.Max(wanted, keepClear - (vertical ? natural.Top : natural.Left));
        _delta = wanted;
        WriteDelta(_delta);
        Place();
    }

    public void Dispose()
    {
        FloatingSettings.Changed -= OnFloatingSettingsChanged;
        SettingsStore.Changed -= OnSettingsChanged;
        _widget.EnvironmentChanged -= OnEnvironmentChanged;
        ReleaseHole(NativeMethods.FindWindow("Shell_TrayWnd", null));
        _settleTimer.Stop();
        _orderTimer.Stop();
        _fullscreenTimer.Stop();
        StopGlide();
        Unhook();
    }

    private void Embed(IntPtr taskbar, PxRect taskbarPx, PxRect screenSlot, bool allowReparent)
    {
        StopGlide();
        var local = new PxRect(
            screenSlot.Left - taskbarPx.Left,
            screenSlot.Top - taskbarPx.Top,
            screenSlot.Right - taskbarPx.Left,
            screenSlot.Bottom - taskbarPx.Top);

        _orderTimer.Stop();
        _widget.PinTopmost = false;
        _widget.HeldHidden = false;
        if (allowReparent || NativeMethods.GetParent(_widget.Handle) != taskbar)
            Reparent(taskbar);
        if (NativeMethods.GetParent(_widget.Handle) != taskbar)
        {
            DockOver(screenSlot, lifted: false);
            return;
        }

        // Read before the bars move: just outside their slot, at the top and bottom edge, where no button sits.
        // Reading the screen is slow, so it is not done on every step of a drag, but at most once a second.
        long now = Environment.TickCount64;
        if (!_widget.IsDragging)
        {
            // With the taskbar hidden (auto-hide) or sliding, its slot is off the screen or over other
            // windows: reading then would give the wrong colour, so the last good reading is kept.
            var monitor = NativeMethods.MonitorFromWindow(taskbar, NativeMethods.MonitorDefaultToNearest);
            var info = NativeMethods.MonitorInfo.Create();
            bool shown = monitor != IntPtr.Zero && NativeMethods.GetMonitorInfo(monitor, ref info)
                && taskbarPx.Left >= info.Monitor.Left - 1 && taskbarPx.Right <= info.Monitor.Right + 1
                && taskbarPx.Top >= info.Monitor.Top - 1 && taskbarPx.Bottom <= info.Monitor.Bottom + 1;
            // Read at once when the taskbar has just come back, otherwise at most once a second.
            bool justShown = shown && !_taskbarWasShown;
            _taskbarWasShown = shown;
            if (shown && (justShown || now - _lastBackdropRead >= 1000))
            {
                _lastBackdropRead = now;
                if (SampleTaskbar(screenSlot) is { } sample)
                    _widget.Backdrop = sample;
            }
        }

        KeepAboveSiblings();
        ShowSlot(local, topmost: false);
    }

    /// <summary>The colour of the taskbar beside <paramref name="slot"/>, or null when it cannot be read.</summary>
    private static Avalonia.Media.Color? SampleTaskbar(PxRect slot)
    {
        var dc = NativeMethods.GetDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
            return null;
        try
        {
            int r = 0, g = 0, b = 0, n = 0;
            foreach (int x in new[] { slot.Left - 3, slot.Right + 3 })
            {
                foreach (int y in new[] { slot.Top + 2, slot.Bottom - 3 })
                {
                    uint pixel = NativeMethods.GetPixel(dc, x, y);
                    if (pixel == 0xFFFFFFFF)
                        continue;
                    r += (int)(pixel & 0xFF);
                    g += (int)((pixel >> 8) & 0xFF);
                    b += (int)((pixel >> 16) & 0xFF);
                    n++;
                }
            }

            return n == 0 ? null : Avalonia.Media.Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, dc);
        }
    }

    private void DockOver(PxRect screenSlot, bool lifted)
    {
        if (_widget.PinTopmost
            && !_widget.HeldHidden
            && _widget.LockedSlot is { } locked
            && locked.Left == screenSlot.Left
            && locked.Top == screenSlot.Top
            && locked.Width == screenSlot.Width
            && locked.Height == screenSlot.Height)
        {
            // Same slot, but the taskbar may have been raised above the bars since.
            _lifted = lifted;
            RaiseAboveTaskbar(NativeMethods.FindWindow("Shell_TrayWnd", null));
            StartOrderWatch();
            ArmLiftWatch(lifted);
            return;
        }

        Embedded = _widget.Embedded = false;
        _widget.PinTopmost = true;
        _widget.HeldHidden = false;
        _lifted = lifted;
        MakePopup();
        _widget.Topmost = true;
        ShowSlot(screenSlot, topmost: true);
        StartOrderWatch();
        ArmLiftWatch(lifted);
    }

    private void StartOrderWatch()
    {
        if (!_orderTimer.IsEnabled)
            _orderTimer.Start();
    }

    private void OnOrderTick()
    {
        if (!_widget.IsAlive || _widget.IsDragging)
            return;

        // While lifted the bars sit beside the taskbar, so the order does not matter. The lift
        // watch keeps placing them until the taskbar is back in the bars' band.
        if (!_widget.PinTopmost || _widget.HeldHidden || _lifted)
            return;

        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero)
            return;

        // Task View moves the taskbar into a band above the bars and, with Start11, leaves it
        // there after it closes. No topmost window can sit over a taskbar in a higher band.
        // An island sits outside the taskbar's region, so the band does not hide it.
        // Floating bars are clear of the taskbar as well.
        if (!_onIsland && !_floating && !UiAccessActive && TaskbarInOtherBand(taskbar))
        {
            Place();
            return;
        }

        RaiseAboveTaskbar(taskbar);
    }

    /// <summary>
    /// True when the taskbar is in another window band than the bars and cannot be reached
    /// from them in the z-order. A normal topmost window cannot be placed above it.
    /// </summary>
    private bool TaskbarInOtherBand(IntPtr taskbar)
    {
        try
        {
            return NativeMethods.GetWindowBand(taskbar, out var taskbarBand)
                && NativeMethods.GetWindowBand(_widget.Handle, out var widgetBand)
                && widgetBand != NativeMethods.UiAccessBand
                && taskbarBand != widgetBand
                && !SameBand(_widget.Handle, taskbar);
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static bool SameBand(IntPtr window, IntPtr other)
    {
        // GetWindow only walks the siblings of one band. The taskbar shows up in the chain
        // of the bars when it shares their band, and never when it is in a higher one.
        return Reaches(window, other, NativeMethods.GwHwndPrev) || Reaches(window, other, NativeMethods.GwHwndNext);
    }

    private static bool Reaches(IntPtr window, IntPtr other, uint direction)
    {
        var current = window;
        for (int i = 0; i < 4096; i++)
        {
            current = NativeMethods.GetWindow(current, direction);
            if (current == IntPtr.Zero)
                return false;
            if (current == other)
                return true;
        }

        return false;
    }

    private void RaiseAboveTaskbar(IntPtr taskbar)
    {
        if (taskbar == IntPtr.Zero || !Reaches(_widget.Handle, taskbar, NativeMethods.GwHwndPrev))
            return;

        NativeMethods.SetWindowPos(
            _widget.Handle,
            NativeMethods.HwndTopMost,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);
    }

    private void ArmLiftWatch(bool lifted)
    {
        if (!lifted)
            return;
        _settleRemaining = 8;
        _settleTimer.Stop();
        _settleTimer.Start();
    }

    /// <summary>
    /// True when the taskbar has left the desktop band. A child inherits that band, so this
    /// looks at the taskbar only: comparing it with the bars would undo the cut on the next tick.
    /// </summary>
    private static bool TaskbarRaised(IntPtr taskbar)
    {
        try
        {
            return NativeMethods.GetWindowBand(taskbar, out var band) && band != NativeMethods.DesktopBand;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// Cuts the bars' slot out of a rectangular taskbar. The higher band then no longer covers
    /// those pixels, and the bars stay where they are. A complex region belongs to Start11.
    /// </summary>
    private bool HoldInsideTaskbar(IntPtr taskbar, PxRect taskbarPx, PxRect slot)
    {
        // Start11 clears the region of the raised taskbar, which undoes this cut. Cutting again each
        // time would flicker the bars, so after a few losses in a row the cut is dropped.
        if (_holeOpen)
        {
            bool intact = HoleIntact(taskbar, taskbarPx);
            bool couldCut = _cutGuard.MayCut;
            _cutGuard.Report(intact);
            if (couldCut && !_cutGuard.MayCut)
            {
                _regionOwnedElsewhere = true;
                AppLog.Info("Taskbar region keeps being reset by another program, it is no longer cut");
            }
        }

        if (!_cutGuard.MayCut)
            return false;
        if (!CanCutTaskbar(taskbar))
            return false;
        if (_holeOpen
            && slot.Left == _holeSlot.Left
            && slot.Top == _holeSlot.Top
            && slot.Width == _holeSlot.Width
            && slot.Height == _holeSlot.Height
            && HoleIntact(taskbar, taskbarPx))
            return true;

        int left = slot.Left - taskbarPx.Left;
        int top = slot.Top - taskbarPx.Top;
        int right = left + slot.Width;
        int bottom = top + slot.Height;
        if (left < 0 || top < 0 || right > taskbarPx.Width || bottom > taskbarPx.Height)
            return false;

        IntPtr window = NativeMethods.CreateRectRgn(0, 0, taskbarPx.Width, taskbarPx.Height);
        IntPtr gap = NativeMethods.CreateRectRgn(left, top, right, bottom);
        if (window == IntPtr.Zero || gap == IntPtr.Zero)
        {
            if (window != IntPtr.Zero)
                NativeMethods.DeleteObject(window);
            if (gap != IntPtr.Zero)
                NativeMethods.DeleteObject(gap);
            return false;
        }

        int combined = NativeMethods.CombineRgn(window, window, gap, NativeMethods.RgnDiff);
        NativeMethods.DeleteObject(gap);
        if (combined == 0)
        {
            NativeMethods.DeleteObject(window);
            return false;
        }

        // SetWindowRgn takes ownership of the region when it succeeds.
        if (NativeMethods.SetWindowRgn(taskbar, window, true) == 0)
        {
            NativeMethods.DeleteObject(window);
            return false;
        }

        _holeOpen = true;
        _holeSlot = slot;
        return true;
    }

    /// <summary>
    /// A taskbar in a higher band can only be cut. Start11 shapes its taskbar with a complex region
    /// of its own, and the cut goes over it: the guard gives up if it keeps being put back.
    /// An empty region has nothing to cut.
    /// </summary>
    private static bool CanCutTaskbar(IntPtr taskbar) => RegionKind(taskbar) != NullRegion;

    /// <summary>
    /// True while the hole for the bars is still in the taskbar region. A complex region alone
    /// does not say so: Start11 puts a complex region of its own back, and that one has no hole.
    /// </summary>
    private bool HoleIntact(IntPtr taskbar, PxRect taskbarPx)
    {
        var probe = NativeMethods.CreateRectRgn(0, 0, 0, 0);
        if (probe == IntPtr.Zero)
            return true;
        try
        {
            int kind = NativeMethods.GetWindowRgn(taskbar, probe);
            if (kind == 0 || kind == NullRegion)
                return false;
            int x = _holeSlot.Left - taskbarPx.Left + (_holeSlot.Width / 2);
            int y = _holeSlot.Top - taskbarPx.Top + (_holeSlot.Height / 2);
            return !NativeMethods.PtInRegion(probe, x, y);
        }
        finally
        {
            NativeMethods.DeleteObject(probe);
        }
    }

    private const int NullRegion = 1;

    private static int RegionKind(IntPtr window)
    {
        var probe = NativeMethods.CreateRectRgn(0, 0, 0, 0);
        if (probe == IntPtr.Zero)
            return NativeMethods.ComplexRegion;
        try
        {
            return NativeMethods.GetWindowRgn(window, probe);
        }
        finally
        {
            NativeMethods.DeleteObject(probe);
        }
    }

    private void ReleaseHole(IntPtr taskbar)
    {
        if (!_holeOpen)
            return;
        if (taskbar != IntPtr.Zero)
            NativeMethods.SetWindowRgn(taskbar, IntPtr.Zero, true);
        _holeOpen = false;
        _holeSlot = default;
    }

    private void ShowSlot(PxRect slot, bool topmost)
    {
        bool glide = _glideNext && SettingsStore.Current.GlideBars;
        _glideNext = false;
        if (_glideTimer.IsEnabled)
        {
            // Already gliding there; the same placement asked again must not restart it.
            if (_glideTo == slot && _glideTopmost == topmost)
                return;
            _glideTimer.Stop();
        }

        if (glide
            && topmost
            && !_widget.HeldHidden
            && !_widget.IsDragging
            && NativeMethods.IsWindowVisible(_widget.Handle)
            && NativeMethods.GetWindowRect(_widget.Handle, out var now))
        {
            var from = new PxRect(now.Left, now.Top, now.Right, now.Bottom);
            if (from != slot && !from.IsEmpty)
            {
                _glideFrom = from;
                _glideTo = slot;
                _glideTopmost = topmost;
                _glideClock.Restart();
                _glideTimer.Start();
                return;
            }
        }

        SetSlot(slot, topmost);
    }

    private void OnGlideTick()
    {
        if (!_widget.IsAlive || _widget.IsDragging || _widget.HeldHidden)
        {
            _glideTimer.Stop();
            return;
        }

        long elapsed = _glideClock.ElapsedMilliseconds;
        if (elapsed >= SlotGlide.DurationMs)
        {
            _glideTimer.Stop();
            SetSlot(_glideTo, _glideTopmost);
            return;
        }

        var step = SlotGlide.At(_glideFrom, _glideTo, elapsed);
        _widget.LockedSlot = step;
        NativeMethods.SetWindowPos(
            _widget.Handle,
            _glideTopmost ? NativeMethods.HwndTopMost : IntPtr.Zero,
            step.Left,
            step.Top,
            step.Width,
            step.Height,
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);
    }

    private void StopGlide()
    {
        _glideNext = false;
        _glideTimer.Stop();
    }

    private void SetSlot(PxRect slot, bool topmost)
    {
        _widget.LockedSlot = slot;
        NativeMethods.SetWindowPos(
            _widget.Handle,
            topmost ? NativeMethods.HwndTopMost : IntPtr.Zero,
            slot.Left,
            slot.Top,
            slot.Width,
            slot.Height,
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow | NativeMethods.SwpFrameChanged);
        NativeMethods.RedrawWindow(
            _widget.Handle,
            IntPtr.Zero,
            IntPtr.Zero,
            NativeMethods.RdwInvalidate | NativeMethods.RdwNoErase | NativeMethods.RdwUpdateNow);
    }

    private void MakePopup()
    {
        var hwnd = _widget.Handle;
        int style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlStyle);
        if ((style & NativeMethods.WsChild) != 0 || NativeMethods.GetParent(hwnd) != IntPtr.Zero)
        {
            style &= ~NativeMethods.WsChild;
            style |= NativeMethods.WsPopup | NativeMethods.WsVisible;
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GwlStyle, style);
            NativeMethods.SetParent(hwnd, IntPtr.Zero);
        }

        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlExStyle);
        int wanted = exStyle | NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate | NativeMethods.WsExTopMost;
        if (wanted != exStyle)
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GwlExStyle, wanted);
    }

    private void Reparent(IntPtr taskbar)
    {
        var hwnd = _widget.Handle;
        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlExStyle);
        exStyle &= ~NativeMethods.WsExTopMost;
        exStyle |= NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate;
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GwlExStyle, exStyle);

        if (NativeMethods.GetParent(hwnd) == taskbar)
        {
            Embedded = _widget.Embedded = true;
            KeepAboveSiblings();
            return;
        }

        int style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlStyle);
        style &= ~NativeMethods.WsPopup;
        style &= ~NativeMethods.WsClipSiblings;
        style |= NativeMethods.WsChild | NativeMethods.WsVisible;
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GwlStyle, style);
        NativeMethods.SetParent(hwnd, taskbar);
        Embedded = _widget.Embedded = NativeMethods.GetParent(hwnd) == taskbar;
        if (Embedded)
            _widget.Topmost = false;
    }

    private static bool DrawOverTaskbar(IntPtr taskbar)
    {
        // 22000 is Windows 11. The XAML taskbar presents its own surface and not a foreign child.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            return true;
        if (NativeMethods.FindWindowEx(taskbar, IntPtr.Zero, XamlBridgeClass, null) != IntPtr.Zero)
            return true;

        IntPtr child = IntPtr.Zero;
        while ((child = NativeMethods.FindWindowEx(taskbar, child, null, null)) != IntPtr.Zero)
        {
            if (NativeMethods.FindWindowEx(child, IntPtr.Zero, XamlBridgeClass, null) != IntPtr.Zero)
                return true;
        }

        return false;
    }

    private void OnSettleTick()
    {
        if (!_widget.IsAlive || _widget.IsDragging)
        {
            _settleTimer.Stop();
            return;
        }

        Place();
        if (--_settleRemaining <= 0)
            _settleTimer.Stop();
    }

    private void WatchTaskbar()
    {
        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero)
            return;
        var thread = NativeMethods.GetWindowThreadProcessId(taskbar, out var process);
        if (_taskbarHook != IntPtr.Zero && thread == _hookedThread)
            return;

        Unhook();
        _taskbarHook = NativeMethods.SetWinEventHook(
            EventObjectCreate,
            EventObjectLocationChange,
            IntPtr.Zero,
            _onTaskbarEvent,
            process,
            thread,
            NativeMethods.WineventOutOfContext | NativeMethods.WineventSkipOwnProcess);
        _hookedThread = _taskbarHook == IntPtr.Zero ? 0 : thread;
    }

    private void Unhook()
    {
        if (_taskbarHook == IntPtr.Zero)
            return;
        NativeMethods.UnhookWinEvent(_taskbarHook);
        _taskbarHook = IntPtr.Zero;
        _hookedThread = 0;
    }

    private void OnTaskbarEvent(
        IntPtr hook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint eventThread,
        uint eventTime)
    {
        if (!_widget.IsAlive || _widget.IsDragging || hwnd == IntPtr.Zero || hwnd == _widget.Handle)
            return;
        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero)
            return;
        if (hwnd != taskbar && NativeMethods.GetAncestor(hwnd, NativeMethods.GaRoot) != taskbar)
            return;

        if (_placeQueued)
            return;

        _placeQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _placeQueued = false;
            Place();
            _settleRemaining = 3;
            _settleTimer.Stop();
            _settleTimer.Start();
        });
    }

    private void KeepAboveSiblings()
    {
        if (!_widget.IsAlive)
            return;
        int style = NativeMethods.GetWindowLong(_widget.Handle, NativeMethods.GwlStyle);
        if ((style & NativeMethods.WsClipSiblings) == 0)
            return;
        NativeMethods.SetWindowLong(_widget.Handle, NativeMethods.GwlStyle, style & ~NativeMethods.WsClipSiblings);
    }

    private void HoldHidden()
    {
        StopGlide();
        ReleaseHole(NativeMethods.FindWindow("Shell_TrayWnd", null));
        _orderTimer.Stop();
        Embedded = _widget.Embedded = false;
        _widget.PinTopmost = false;
        _widget.HeldHidden = true;
        _widget.LockedSlot = null;
        _widget.Topmost = false;
        NativeMethods.ShowWindow(_widget.Handle, NativeMethods.SwHide);
    }

    private string? _lastMode;

    /// <summary>Logs how the bars are placed, only when that changes.</summary>
    private void Mode(string mode)
    {
        if (mode == _lastMode)
            return;
        _lastMode = mode;
        AppLog.Info("Placement: " + mode);
    }

    private static string Describe(PxRect rect) => $"{rect.Left},{rect.Top} {rect.Width}x{rect.Height}";

    private void DockFallback()
    {
        ReleaseHole(NativeMethods.FindWindow("Shell_TrayWnd", null));
        Mode("no taskbar found, floating in the screen corner");
        _onIsland = false;
        _windhawk = false;
        _floating = false;
        _widget.Vertical = false;
        _widget.Floating = false;
        _widget.ShowIsland(null);
        Embedded = _widget.Embedded = false;
        _widget.PinTopmost = true;
        _widget.HeldHidden = false;
        if (!_widget.IsAlive)
            return;

        MakePopup();
        var area = _widget.Screens.Primary?.WorkingArea ?? new PixelRect(0, 0, 1280, 720);
        int dpi = DpiOf(_widget.Handle);
        int width = TaskbarLayout.Scale(TaskbarLayout.PreferredWidth, dpi);
        int height = TaskbarLayout.Scale(TaskbarLayout.PreferredHeight, dpi);
        int left = area.Right - width - TaskbarLayout.Scale(12, dpi);
        int top = area.Bottom - height - TaskbarLayout.Scale(8, dpi);
        _widget.Topmost = true;
        ShowSlot(new PxRect(left, top, left + width, top + height), topmost: true);
    }

    private int DpiOf(IntPtr window) => TaskbarDpi(window, _widget.RenderScaling);

    private static int TaskbarDpi(IntPtr window, double fallbackScale)
    {
        try
        {
            uint dpi = window == IntPtr.Zero ? 0 : NativeMethods.GetDpiForWindow(window);
            if (dpi >= 96)
                return (int)dpi;
        }
        catch (EntryPointNotFoundException)
        {
            // GetDpiForWindow arrived in Windows 10 1607. Fall back to the window scale.
        }

        var scaled = (int)Math.Round(96 * fallbackScale);
        return scaled >= 96 ? scaled : 96;
    }

    /// <summary>
    /// Where the bars may not go before, along the taskbar. Windows 10 puts the Start button, the
    /// search box and Task View at the start of the taskbar, above a child window of it, so bars
    /// dragged over them disappear. Windows 11 draws them on its own XAML surface, which is not read here.
    /// </summary>
    private int KeepClearAlong(IntPtr taskbar, PxRect taskbarPx, PxRect trayPx, BarEdge edge)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            return TaskbarLayout.NoLimit;

        var elements = new List<PxRect>();
        var described = new List<string>();
        IntPtr child = IntPtr.Zero;
        while ((child = NativeMethods.FindWindowEx(taskbar, child, null, null)) != IntPtr.Zero)
        {
            if (child == _widget.Handle
                || !NativeMethods.IsWindowVisible(child)
                || !NativeMethods.GetWindowRect(child, out var found))
                continue;

            var className = new System.Text.StringBuilder(128);
            NativeMethods.GetClassName(child, className, className.Capacity);
            var name = className.ToString();
            var rect = ToPx(found);
            described.Add($"{name} {Describe(rect)}");

            if (name is "TrayNotifyWnd" or XamlBridgeClass)
                continue;

            if (name == "ReBarWindow32")
            {
                // The apps area starts where Start, search and Task View end: what lies before it is
                // one stretch to keep clear.
                bool vertical = TaskbarLayout.IsVertical(edge);
                int before = vertical ? rect.Top - taskbarPx.Top : rect.Left - taskbarPx.Left;
                if (before > 0)
                {
                    elements.Add(vertical
                        ? new PxRect(taskbarPx.Left, taskbarPx.Top, taskbarPx.Right, rect.Top)
                        : new PxRect(taskbarPx.Left, taskbarPx.Top, rect.Left, taskbarPx.Bottom));
                }

                continue;
            }

            elements.Add(rect);
        }

        int limit = TaskbarLayout.KeepClearAlong(taskbarPx, trayPx, edge, elements);
        LogKeepClear($"keep clear of the start of the taskbar up to {(limit == TaskbarLayout.NoLimit ? "nothing" : limit.ToString())}; "
            + $"taskbar {Describe(taskbarPx)}, children: {string.Join(", ", described)}");
        return limit;
    }

    private string? _lastKeepClear;

    /// <summary>Logs what keeps the bars off the start of the taskbar, only when it changes.</summary>
    private void LogKeepClear(string text)
    {
        if (text == _lastKeepClear)
            return;
        _lastKeepClear = text;
        AppLog.Info("Placement: " + text);
    }

    private static IntPtr FindTray(IntPtr taskbar)
    {
        var direct = NativeMethods.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (direct != IntPtr.Zero)
            return direct;

        IntPtr child = IntPtr.Zero;
        while ((child = NativeMethods.FindWindowEx(taskbar, child, null, null)) != IntPtr.Zero)
        {
            var nested = NativeMethods.FindWindowEx(child, IntPtr.Zero, "TrayNotifyWnd", null);
            if (nested != IntPtr.Zero)
                return nested;
        }

        return IntPtr.Zero;
    }

    private static PxRect ToPx(NativeMethods.Rect rect) => new(rect.Left, rect.Top, rect.Right, rect.Bottom);

    // Probe the same slots as placement, independently of the user's current island preference.
    internal static IslandAdvice CheckIsland(TaskbarKind kind)
    {
        if (!OperatingSystem.IsWindows())
            return default;
        var taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var rect))
            return new(false, "Não foi possível detectar a barra de tarefas.");
        var bounds = ToPx(rect);
        var edge = TaskbarLayout.DetectEdge(bounds, MonitorOf(taskbar, rect));
        if (TaskbarLayout.IsVertical(edge))
            return new(false, "Na vertical, o CursorMeter usa indicadores circulares.", Vertical: true);
        if (kind == TaskbarKind.Windows || !DrawOverTaskbar(taskbar))
            return new(false, "A barra de tarefas usa barras integradas.");
        int dpi = TaskbarDpi(taskbar, 1);
        if (kind == TaskbarKind.Windhawk)
        {
            if (WindhawkTheme.Current() is not { } info)
                return new(false, "Activa o mod Adaptive Taskbar Island no Windhawk para usar a ilha.");
            var limit = WindhawkIsland.WidthLimit(bounds.Width, info, SettingsStore.Current.IslandMarginLeft, dpi);
            return limit.AvailablePx < WindhawkIsland.MinWidthPx
                ? new(false, $"Reserva pelo menos {WindhawkIsland.MinWidthPx} px livres após as margens ou reduz a margem esquerda em Estilo ilha.", WidthLimit: limit)
                : new(true, "O Windhawk reservou espaço para a ilha à esquerda.", WidthLimit: limit);
        }
        if (FindIsland(taskbar, bounds, edge, dpi, 0, out var noRoom) is not null)
            return new(true, "O CursorMeter pode acompanhar o estilo das ilhas do Start11.");
        return noRoom is not null
            ? new(false, "Não há espaço para a ilha neste momento. Com o estilo ilha ligado, as barras podem flutuar.")
            : new(false, "O estilo ilha requer o Start11 v3 com Taskbar Islands activo numa barra horizontal.");
    }

    /// <summary>The bounds of every screen, in screen pixels.</summary>
    private static List<PxRect> Monitors()
    {
        var screens = new List<PxRect>();
        NativeMethods.MonitorEnumProc collect = (IntPtr monitor, IntPtr dc, ref NativeMethods.Rect rect, IntPtr data) =>
        {
            screens.Add(ToPx(rect));
            return true;
        };
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, collect, IntPtr.Zero);
        GC.KeepAlive(collect);
        return screens;
    }

    /// <summary>
    /// The bars as the island on the left of a Windhawk taskbar: the look, and the slot in screen
    /// pixels in <paramref name="slot"/>. Null when the Adaptive Taskbar Island mod is not on, the
    /// taskbar is not along the top or bottom, or the left reserve leaves no room. The bars are then
    /// placed beside the notification area, as on a taskbar that nothing else shapes.
    /// </summary>
    private static IslandLook? WindhawkIslandLook(PxRect taskbarPx, BarEdge edge, int dpi, out PxRect slot)
    {
        slot = default;
        if (TaskbarLayout.IsVertical(edge) || WindhawkTheme.Current() is not { } info)
            return null;

        var settings = SettingsStore.Current;
        double taskbarDip = taskbarPx.Height * 96d / Math.Max(96, dpi);
        int Physical(double dip) => (int)Math.Round(dip * Math.Max(96, dpi) / 96d);
        slot = WindhawkIsland.Slot(
            taskbarPx,
            edge,
            info.LeftReservePx,
            info.SafetyGapPx,
            Physical(settings.IslandWidth),
            Physical(WindhawkTheme.Height(settings, info, taskbarDip)),
            Physical(settings.IslandMarginLeft),
            Physical(WindhawkTheme.MarginBottom(settings, info)));
        return slot.IsEmpty ? null : WindhawkTheme.Look(settings, info, dpi);
    }

    /// <summary>An islands taskbar with no room for the bars: how they should look while floating.</summary>
    private sealed record NoRoom(IslandLook Look, int Height, int EdgeMargin, int Room);

    /// <summary>
    /// The slot for the bars as an island of their own: the corner before the first island, or
    /// the free stretch beside the Start or tray island, wherever Start11 aligns its buttons.
    /// When the taskbar is made of islands but no stretch has room, null is returned and <paramref name="noRoom"/> says how
    /// the bars should look when floating instead. <paramref name="extra"/> widens the room the
    /// bars ask for, so floating bars do not flip back and forth as the apps island grows.
    /// </summary>
    private static (PxRect Slot, IslandLook Look)? FindIsland(IntPtr taskbar, PxRect taskbarPx, BarEdge edge, int dpi, int extra, out NoRoom? noRoom)
    {
        noRoom = null;
        if (edge is not (BarEdge.Bottom or BarEdge.Top))
            return null;

        // The solid and rounded styles of Start11 leave one rectangle or one rounded bar, not islands.
        // Islands merge into one when the apps reach the tray, which only the chosen style tells apart.
        var islands = TaskbarIslands.FromRegion(RegionRects(taskbar));
        var style = Start11Theme.Read() ?? Start11Theme.Default;
        if (!TaskbarIslands.AreIslands(islands, style.Islands == true))
            return null;

        bool maximised = style.MaxBackground is not null && MaximisedWindowOn(taskbar);
        var look = style.Look(TaskbarIslands.CornerRadius(islands[0].Corner), maximised).At(dpi) with { Shape = TaskbarIslands.ShapeOf(islands[0]) };
        var slot = TaskbarIslands.BarsSlot(
            taskbarPx,
            islands,
            TaskbarLayout.Scale(TaskbarLayout.PreferredWidth, dpi),
            TaskbarLayout.Scale(160, dpi) + extra);
        if (slot.IsEmpty)
        {
            noRoom = new NoRoom(
                look,
                islands[0].Bounds.Height,
                Math.Max(0, taskbarPx.Width - islands[^1].Bounds.Right),
                TaskbarIslands.Room(taskbarPx, islands));
            return null;
        }

        int margin = look.Margin;
        return (new PxRect(slot.Left - margin, slot.Top - margin, slot.Right + margin, slot.Bottom + margin), look);
    }

    /// <summary>The rectangles of a window region, relative to the window. Empty when it has none.</summary>
    private static List<PxRect> RegionRects(IntPtr window)
    {
        var rects = new List<PxRect>();
        var region = NativeMethods.CreateRectRgn(0, 0, 0, 0);
        if (region == IntPtr.Zero)
            return rects;
        try
        {
            if (NativeMethods.GetWindowRgn(window, region) < NativeMethods.SimpleRegion)
                return rects;
            uint size = NativeMethods.GetRegionData(region, 0, IntPtr.Zero);
            if (size < 32)
                return rects;

            // RGNDATAHEADER is 32 bytes, with the rectangle count at offset 8; RECTs follow.
            var data = Marshal.AllocHGlobal((int)size);
            try
            {
                if (NativeMethods.GetRegionData(region, size, data) == 0)
                    return rects;
                int count = Marshal.ReadInt32(data, 8);
                for (int i = 0; i < count && 32 + ((i + 1) * 16) <= size; i++)
                {
                    int offset = 32 + (i * 16);
                    rects.Add(new PxRect(
                        Marshal.ReadInt32(data, offset),
                        Marshal.ReadInt32(data, offset + 4),
                        Marshal.ReadInt32(data, offset + 8),
                        Marshal.ReadInt32(data, offset + 12)));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(data);
            }
        }
        finally
        {
            NativeMethods.DeleteObject(region);
        }

        return rects;
    }

    private static PxRect MonitorOf(IntPtr taskbar, NativeMethods.Rect taskbarRect)
    {
        var monitor = NativeMethods.MonitorFromWindow(taskbar, NativeMethods.MonitorDefaultToNearest);
        var info = NativeMethods.MonitorInfo.Create();
        if (monitor != IntPtr.Zero && NativeMethods.GetMonitorInfo(monitor, ref info))
            return ToPx(info.Monitor);
        return new PxRect(0, 0, Math.Max(taskbarRect.Right, 1), Math.Max(taskbarRect.Bottom, 1));
    }

    private static string OffsetPath
    {
        get
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CursorMeter");
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, "offset.txt");
        }
    }

    private static int ReadDelta()
    {
        try
        {
            var path = OffsetPath;
            return File.Exists(path) && int.TryParse(File.ReadAllText(path), out var delta) ? delta : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    private static void WriteDelta(int delta)
    {
        try
        {
            File.WriteAllText(OffsetPath, delta.ToString());
        }
        catch (IOException)
        {
        }
    }
}
