using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CursorMeter.App.Windows;

namespace CursorMeter.App;

/// <summary>
/// What the settings panel needs from the rest of the app: the switches that live outside
/// <c>settings.txt</c> (starting with the session, hiding the floating bars) and the floating position.
/// </summary>
internal sealed record SettingsHooks(MenuEntry? Startup, MenuEntry? FloatingHidden, Action? ResetFloatingPosition);

/// <summary>
/// The settings panel, laid out like Start11's: sections on the left, one card per setting on the
/// right and a live preview of the bars on top. Every change is saved and applied at once.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private static readonly IBrush CardFill = Solid("#222222");
    private static readonly IBrush CardEdge = Solid("#33FFFFFF");
    private static readonly IBrush TitleText = Solid("#ECEAE2");
    private static readonly IBrush SecondaryText = Solid("#B0ACA0");
    private static readonly IBrush WarningText = Solid("#FFBF75");

    private readonly SettingsHooks _hooks;
    private readonly TextBlock _heading = new() { FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = TitleText, Margin = new Thickness(0, 0, 0, 14) };
    private readonly TextBlock _caption = new() { FontSize = 12, Foreground = Brushes.White };
    private readonly bool _bars = OperatingSystem.IsWindows();
    private readonly ListBox _sections = new() { Width = 202, Background = Brushes.Transparent };
    private readonly ScrollViewer _page = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    private readonly Border _previewBox = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(18, 14), Margin = new Thickness(0, 0, 0, 12) };
    private readonly Border _verticalTaskbar;
    private readonly QuotaBars _rings = new() { Vertical = true, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly QuotaBars _preview = new()
    {
        Width = TaskbarLayout.PreferredWidth,
        Height = TaskbarLayout.PreferredHeight,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    private readonly List<(string Name, bool Preview, Func<Control> Build)> _pages = [];

    public SettingsWindow(SettingsHooks hooks)
    {
        _hooks = hooks;
        Title = "Definições do CursorMeter";
        Icon = AppIcon.Create();
        Width = 860;
        Height = 640;
        MinWidth = 720;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Solid("#181818");
        FontSize = 13;

        BuildPages(null);
        _sections.SelectionChanged += (_, _) =>
        {
            if (!_rebuilding)
                ShowPage();
        };

        _previewBox.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse("#203653"), 0),
                new GradientStop(Color.Parse("#235B62"), 1),
            ],
        };
        _previewBox.Child = new StackPanel
        {
            Spacing = 6,
            Children = { _caption, new Viewbox { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, Child = _preview } },
        };

        _verticalTaskbar = VerticalTaskbar(_rings);
        var right = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto,*"), Margin = new Thickness(8, 20, 20, 16) };
        Grid.SetColumnSpan(_heading, 2);
        right.Children.Add(_heading);
        Grid.SetColumn(_verticalTaskbar, 1);
        Grid.SetRow(_verticalTaskbar, 2);
        right.Children.Add(_verticalTaskbar);
        Grid.SetRow(_previewBox, 1);
        Grid.SetRow(_page, 2);
        right.Children.Add(_previewBox);
        right.Children.Add(_page);

        var title = new TextBlock
        {
            Text = "Definições",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = TitleText,
            Margin = new Thickness(20, 20, 0, 14),
        };
        var left = new DockPanel { Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(title, Dock.Top);
        left.Children.Add(title);
        left.Children.Add(_sections);

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        layout.Children.Add(left);
        layout.Children.Add(right);
        Content = layout;

        ShowPage();
        Opened += (_, _) => UpdatePreview();
        Activated += (_, _) => RefreshTaskbar();
        SettingsStore.Changed += OnStoreChanged;
    }

    private const string TaskbarPageName = "Barra de tarefas";
    private const string IslandPageName = "Estilo ilha";
    private const string RingPageName = "Indicadores circulares";
    private const string AppearancePageName = "Aspecto geral";
    private const string FloatingPageName = "Barras flutuantes";

    private WindhawkTaskbar? _windhawk;
    private Start11Style? _startStyle;
    private bool StartIslands => _startStyle?.Islands == true;
    private static int _manualRadius = 6;
    private IslandAdvice _advice;
    private bool _rebuilding;

    /// <summary>
    /// The taskbar the sections are laid out for: what the user chose, or what the app would suggest
    /// before they have said. Settings that only make sense with one taskbar sit in a section of their own.
    /// </summary>
    private static TaskbarKind Kind => Settings.Taskbar ?? TaskbarSetup.Suggest();

    /// <summary>
    /// Keep common sections in the same order across taskbars.
    /// </summary>
    private void BuildPages(string? select)
    {
        _rebuilding = true;
        _pages.Clear();
        _sections.Items.Clear();
        if (_bars)
        {
            var kind = Kind;
            _pages.Add((TaskbarPageName, true, TaskbarPage));
            if (kind != TaskbarKind.Windows)
                _pages.Add((IslandPageName, true, TaskbarIslandPage));
            _pages.Add((FloatingPageName, true, FloatingPage));
            _pages.Add((RingPageName, true, RingPage));
            _pages.Add((AppearancePageName, true, AppearancePage));
            _pages.Add(("Cores", true, ColorsPage));
            _pages.Add(("Utilização e alertas", true, UsagePage));
        }
        else
        {
            _pages.Add(("Aspecto", false, PanelAppearancePage));
            _pages.Add(("Utilização", false, UsagePage));
        }

        _pages.Add(("Geral", false, GeneralPage));

        foreach (var (name, _, _) in _pages)
            _sections.Items.Add(new ListBoxItem { Content = name, Padding = new Thickness(12, 9) });
        int index = select is null ? -1 : _pages.FindIndex(page => page.Name == select);
        _sections.SelectedIndex = Math.Max(0, index);
        _rebuilding = false;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => UpdatePreview();

    protected override void OnClosed(EventArgs e)
    {
        SettingsStore.Changed -= OnStoreChanged;
        base.OnClosed(e);
    }

    private static IBrush Solid(string hex) => new SolidColorBrush(Color.Parse(hex));

    private static AppSettings Settings => SettingsStore.Current;

    private static void Change(Func<AppSettings, AppSettings> change)
    {
        SettingsStore.Update(change);
    }

    private void ShowPage()
    {
        int index = Math.Max(0, _sections.SelectedIndex);
        var (name, preview, build) = _pages[index];
        _heading.Text = name;
        _advice = _bars ? TaskbarEmbedder.CheckIsland(Kind) : default;
        _windhawk = _bars && Kind == TaskbarKind.Windhawk ? WindhawkTheme.Current() : null;
        _startStyle = _bars && Kind == TaskbarKind.Start11 ? Start11Theme.Read() : null;
        bool vertical = preview && (name == RingPageName || (_advice.Vertical && name != IslandPageName));
        _verticalTaskbar.IsVisible = vertical;
        _previewBox.IsVisible = preview && !vertical && (name != IslandPageName || _windhawk is not null || StartIslands || _advice.Recommended);
        _page.Content = build();
        _page.Offset = default;
        UpdatePreview();
    }

    private void RefreshTaskbar()
    {
        if (!_bars)
            return;
        WindhawkTheme.Refresh();
        if (_advice != TaskbarEmbedder.CheckIsland(Kind) ||
            (Kind == TaskbarKind.Windhawk && !Equals(_windhawk, WindhawkTheme.Current())) ||
            (Kind == TaskbarKind.Start11 && _startStyle != Start11Theme.Read()))
            ShowPage();
    }

    private static Border VerticalTaskbar(QuotaBars rings)
    {
        const int width = 64;
        var size = TaskbarLayout.FitSize(new PxRect(0, 0, width, 480), BarEdge.Right, 96);
        rings.Width = size.Width;
        rings.Height = size.Height;

        static TextBlock Icon(string glyph, string color) => new()
        {
            Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 20, Foreground = Solid(color), HorizontalAlignment = HorizontalAlignment.Center,
        };
        var apps = new StackPanel
        {
            Spacing = 18,
            Children = { Icon("\uE782", "#65BCFF"), Icon("\uE721", "#E2E8F0"), Icon("\uE8B7", "#FFD577") },
        };
        var tray = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                rings,
                new Border { Height = 1, Background = CardEdge, Margin = new Thickness(8, 0) },
                Icon("\uE701", "#E2E8F0"),
                new TextBlock { Text = "10:42", Foreground = TitleText, HorizontalAlignment = HorizontalAlignment.Center },
            },
        };
        var strip = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Width = width, Margin = new Thickness(0, 16) };
        Grid.SetRow(tray, 2);
        strip.Children.Add(apps);
        strip.Children.Add(tray);
        return new Border
        {
            Background = Solid("#202632"), BorderBrush = CardEdge, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Margin = new Thickness(4, 0, 0, 0), Child = strip,
            ClipToBounds = true,
        };
    }

    private void UpdatePreview()
    {
        if (_rebuilding || _sections.SelectedIndex < 0)
            return;
        var settings = Settings;
        var page = _pages[_sections.SelectedIndex].Name;
        bool floating = page == FloatingPageName;
        bool box = page == AppearancePageName;
        bool vertical = _verticalTaskbar.IsVisible;
        var preview = vertical ? _rings : _preview;
        bool islandExample = page == IslandPageName || (!box && !floating && settings.UseIsland && _advice.Recommended);
        if (islandExample && _windhawk is not null)
            _previewBox.IsVisible = _advice.WidthLimit is not { AvailablePx: < WindhawkIsland.MinWidthPx };
        if (!_previewBox.IsVisible && !vertical)
            return;
        int dpi = (int)Math.Round(96 * RenderScaling);
        BarFrame frame;
        if (!vertical && islandExample && _windhawk is { } windhawk)
        {
            _caption.Text = "Exemplo · Ilha do Windhawk";
            frame = BarFrame.Resolve(settings, WindhawkTheme.Look(settings, windhawk, dpi), false, RenderScaling);
            _preview.ApplyStyle(BarStyle.From(settings));
            _preview.Width = _advice.WidthLimit?.PreviewWidth(settings.IslandWidth) ?? settings.IslandWidth;
            _preview.Height = WindhawkTheme.Height(settings, windhawk, 56);
        }
        else
        {
            var island = !vertical && Kind == TaskbarKind.Start11 && (islandExample || (floating && settings.UseIsland && StartIslands))
                ? (_startStyle ?? Start11Theme.Default).Look(6 * RenderScaling).At(dpi) : null;
            _caption.Text = floating ? "Exemplo · Barras flutuantes em repouso" :
                island is null ? "Exemplo · Barras integradas" : "Exemplo · Ilha do Start11";
            frame = BarFrame.Resolve(settings, island, floating, RenderScaling);
            preview.ApplyStyle(BarStyle.From(settings, onLight: frame.OnLight, start11: frame.FromStart11, floating: floating));
            _preview.Width = TaskbarLayout.PreferredWidth;
            _preview.Height = TaskbarLayout.PreferredHeight;
        }

        preview.Opacity = floating ? settings.FadedOpacity / 100d : 1;
        preview.ShowFrame(frame.FillBrush, frame.OutlinePen, frame.Radius, frame.Margin, frame.Inset, frame.Shape);
        preview.ShowQuotas(new UsageQuotas(42, 78, null));
    }

    private static TextBlock Reading(string text, bool warning = false) => new()
    {
        Text = warning ? $"Aviso: {text}" : text,
        Foreground = warning ? WarningText : SecondaryText,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 2),
    };

    private Control Start11Readings()
    {
        if (_startStyle is not { } style)
            return Reading("não foi possível ler o Start11. O CursorMeter usa os valores predefinidos do Start11 3: cor do tema do Windows, ilha sólida e contorno de 1,25 px.", true);

        var lines = new StackPanel { Spacing = 4 };
        lines.Children.Add(style.Islands is { } enabled
            ? Reading(enabled ? "Start11: estilo Ilhas ligado." : "Start11: estilo Ilhas desligado.")
            : Reading("não foi possível ler o estado do estilo Ilhas.", true));
        // A pristine Start11 3 writes none of these values: the missing ones are its defaults, not a failure.
        lines.Children.Add(style.Background is { } background
            ? Reading($"Cor lida do Start11: {Hex(background)}.")
            : Reading($"Start11: cor automática, do tema do Windows ({(style.LightTheme ? "claro" : "escuro")}): {Hex(style.AutomaticBackground)}."));
        if (!style.BlurOff)
            lines.Children.Add(Reading("Start11: papel de parede desfocado, a ilha é sólida e a transparência do Start11 não se aplica."));
        else
            lines.Children.Add(style.Alpha is { } alpha
                ? Reading($"Start11: sem desfoque, opacidade lida {Math.Round(alpha * 100d / 255)}% (alfa {alpha}/255).")
                : Reading($"Start11: sem desfoque, opacidade predefinida {Math.Round(Start11Defaults.Alpha * 100d / 255)}%."));
        if (style.Border == false)
            lines.Children.Add(Reading("Start11: contorno desligado."));
        else
        {
            lines.Children.Add(style.Outline is { } outline
                ? Reading($"Contorno lido do Start11: {Hex(outline)}.")
                : Reading("Start11: cor do contorno predefinida."));
            lines.Children.Add(style.Width is { } width
                ? Reading($"Espessura lida do Start11: {width:0.##} px.")
                : Reading($"Start11: espessura predefinida, {Start11Defaults.Width:0.##} px."));
            lines.Children.Add(style is { Glass: true, Outline: not null }
                ? Reading($"Start11: contorno vítreo na cor escolhida, intensidade {style.GlassStrength ?? Start11Defaults.DefaultGlassStrength}%.")
                : style.Glass == true
                ? Reading($"Start11: contorno com brilho (efeito vítreo), intensidade {style.GlassStrength ?? Start11Defaults.DefaultGlassStrength}%.")
                : Reading("Start11: contorno de cor sólida."));
        }
        return lines;
    }

    private Border IslandWidthCard()
    {
        int requested = Settings.IslandWidth;
        if (_advice.WidthLimit is not { } limit)
            return Card("Largura da ilha", "A largura disponível será calculada na barra horizontal.",
                Slide(120, 600, requested, "{0}", value => Change(s => s with { IslandWidth = value })));

        // The final slider step can use the remaining fraction of a DIP. Placement clips it to the reserve.
        int maximum = Math.Min(600, (int)Math.Ceiling(limit.AvailableDip));
        var warning = Reading($"Largura guardada: {requested}. Para a usar, aumenta leftReservePx para pelo menos " +
            $"{limit.RequiredReserve(requested)} px no mod Adaptive Taskbar Island do Windhawk.", true);
        warning.IsVisible = requested > maximum;
        var slider = Slide(Math.Min(120, maximum), maximum, Math.Min(requested, maximum), "{0}", value =>
        {
            warning.IsVisible = false;
            Change(s => s with { IslandWidth = value });
        });
        slider.IsEnabled = maximum > 120;
        string detail = $"Espaço disponível: {limit.AvailablePx} px físicos ({limit.AvailableDip:0.#} à escala de {limit.Dpi * 100d / 96:0}%).";
        return Card("Largura da ilha", detail, slider, warning);
    }

    private Control TaskbarIslandPage()
    {
        if (Kind == TaskbarKind.Start11)
        {
            // Off, the bars outside the island use the radius of Aspecto geral. The radius they had is kept for that.
            var copy = Toggle(Settings.Radius < 0, on => Change(s => s with { Radius = on ? -1 : _manualRadius }));
            return Page(IslandPreference(),
                Group("Leitura do Start11"),
                Start11Readings(),
                Note("Sem espaço, o CursorMeter usa a preferência de Barras flutuantes."),
                Group("Cantos"),
                Card("Copiar cantos da ilha",
                    "Quando as barras não estão na ilha (por exemplo, flutuantes), ficam com os cantos e a forma da ilha do Start11. Desligado, usam o raio de Aspecto geral.",
                    copy),
                MarginsShortcut(),
                Note("O texto e as barras estão em Aspecto geral e as cores em Cores."));
        }
        if (_windhawk is not { } windhawk)
            return Page(Reading("não foi possível ler o mod Adaptive Taskbar Island. Confirma se está activo no Windhawk.", true));
        var island = new List<Control>();

        string reserve = windhawk.DefaultReserveUsed ? "predefinida" : "Windhawk";
        string gap = windhawk.DefaultGapUsed ? "predefinida" : "Windhawk";
        string status = $"Reserva à esquerda: {windhawk.LeftReservePx} px ({reserve}). Distância de segurança: {windhawk.SafetyGapPx} px ({gap}).";

        // What an automatic value comes to, shown while the switch is on.
        int autoHeight = (int)Math.Round(WindhawkTheme.Height(Settings with { IslandHeight = -1 }, windhawk, 56));
        int autoMargin = windhawk.DockBottomGap ?? WindhawkTaskbar.FallbackDockGap;
        int autoRadius = (int)Math.Round(windhawk.DockRadius ?? WindhawkTaskbar.FallbackDockRadius);
        int autoOpacity = windhawk.DockOpacity ?? WindhawkTaskbar.FallbackDockOpacity;
        var dock = BarStyle.ColorOf(windhawk.DockColor) ?? Color.Parse(WindhawkTaskbar.FallbackDockColor);

        island.Add(Group("Dimensões e posição"));
        var width = new ContentControl { Content = IslandWidthCard(), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        island.Add(width);
        island.Add(AutoSlideCard("Altura da ilha", windhawk.DockTopGap is { } top && windhawk.DockBottomGap is { } bottom
            ? $"Windhawk: desconta {top} px em cima e {bottom} px em baixo à altura da barra."
            : $"Aviso: folgas incompletas. Automático usa {WindhawkTaskbar.FallbackDockGap} px por folga em falta.",
            28, 96, Settings.IslandHeight, autoHeight, "{0}", value => Change(s => s with { IslandHeight = value })));
        var preference = new ContentControl { Content = IslandPreference(), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        island.Add(Card("Distância ao ecrã", "Distância da ilha ao bordo esquerdo do ecrã.",
            Slide(0, 64, Settings.IslandMarginLeft, "{0}", value =>
            {
                Change(s => s with { IslandMarginLeft = value });
                var advice = TaskbarEmbedder.CheckIsland(TaskbarKind.Windhawk);
                if (_advice != advice)
                {
                    _advice = advice;
                    preference.Content = IslandPreference();
                    width.Content = IslandWidthCard();
                    UpdatePreview();
                }
            })));
        island.Add(AutoSlideCard("Distância à base", windhawk.DockBottomGap is null
            ? $"Aviso: margem não lida. Automático usa {autoMargin} px por predefinição."
            : $"Windhawk: {autoMargin} px.",
            0, 32, Settings.IslandMarginBottom, autoMargin, "{0}", value => Change(s => s with { IslandMarginBottom = value })));
        island.Add(Group("Fundo e cantos"));
        island.Add(AutoSlideCard("Raio dos cantos", windhawk.DockRadius is null
            ? $"Aviso: raio não lido. Automático usa {autoRadius} px por predefinição."
            : $"Windhawk: {windhawk.DockRadius} px.",
            0, 32, Settings.IslandRadius, autoRadius, "{0}", value => Change(s => s with { IslandRadius = value })));
        island.Add(ColorCard("Cor do fundo", windhawk.DockColor is null
            ? $"Aviso: cor não lida. Repor usa {Hex(dock)} por predefinição."
            : $"Repor usa a cor lida do Windhawk: {Hex(dock)}.",
            s => s.IslandBackground, (s, c) => s with { IslandBackground = c }, new Avalonia.Media.Immutable.ImmutableSolidColorBrush(dock)));
        string opacitySource = windhawk.DockOpacity is { } detected
            ? $"Windhawk: {detected}% de opacidade ({100 - detected}% de transparência)."
            : $"Aviso: opacidade não lida do Windhawk. Automático usa {autoOpacity}% por predefinição.";
        island.Add(AutoSlideCard("Opacidade do fundo", opacitySource,
            0, 100, Settings.IslandOpacity, autoOpacity, "{0}%", value => Change(s => s with { IslandOpacity = value })));
        var cards = new List<Control>
        {
            preference,
            Reading(status, windhawk.DefaultReserveUsed || windhawk.DefaultGapUsed),
        };
        cards.AddRange(island);
        cards.Add(Note("O texto, a espessura das barras e as margens internas estão em Aspecto geral."));
        cards.Add(MarginsShortcut());
        cards.Add(ResetButton("Repor a ilha", () => Change(s => s with
        {
            IslandWidth = AppSettings.DefaultIslandWidth,
            IslandHeight = -1,
            IslandMarginLeft = AppSettings.DefaultIslandMarginLeft,
            IslandMarginBottom = -1,
            IslandRadius = -1,
            IslandBackground = null,
            IslandOpacity = -1,
        })));
        return Page(cards.ToArray());
    }

    /// <summary>A slider with a switch to leave the value to the taskbar style. -1 is automatic.</summary>
    private static Border AutoSlideCard(string title, string description, int min, int max, int value, int shownWhenAuto, string format, Action<int> changed)
    {
        bool auto = value < 0;
        int manual = auto ? Math.Clamp(shownWhenAuto, min, max) : value;
        var slide = Slide(min, max, auto ? shownWhenAuto : value, format, next =>
        {
            if (!auto)
                changed(manual = next);
        });
        var slider = (Slider)slide.Children[0];
        slide.IsEnabled = !auto;
        var toggle = new CheckBox
        {
            IsChecked = auto,
            Content = "Automático",
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 0),
        };
        toggle.IsCheckedChanged += (_, _) =>
        {
            auto = true;
            bool on = toggle.IsChecked == true;
            slider.Value = on ? Math.Clamp(shownWhenAuto, min, max) : manual;
            auto = on;
            slide.IsEnabled = !on;
            changed(on ? -1 : manual);
        };
        return Card(title, description, slide, belowDescription: toggle);
    }

    // ---- pages -----------------------------------------------------------------------------

    private Control AppearancePage()
    {
        var kind = Kind;
        bool start11 = kind == TaskbarKind.Start11;
        // Following Start11 means nothing with another taskbar, so the choice is only offered with Start11.
        // A theme saved earlier and kept is shown as Automático, which is how the bars treat it.
        var theme = Combo(
            start11 ? ["Automático", "Escuro", "Transparente", "Seguir o Start11"] : ["Automático", "Escuro", "Transparente"],
            start11 || Settings.Theme != BarTheme.Start11 ? (int)Settings.Theme : (int)BarTheme.Auto,
            index =>
            {
                var picked = (BarTheme)index;
                if (Settings.Theme == picked)
                    return;
                if (picked != BarTheme.Dark)
                {
                    Change(s => s with { Theme = picked });
                    return;
                }

                // The dark box is solid with the text of the original colours: the opacity and the text colours
                // left over from another theme would make it translucent or hard to read.
                Change(s => s with { Theme = picked, BackgroundOpacity = 100, TextColor = null, MutedColor = null });
                Dispatcher.UIThread.Post(ShowPage);
            });

        var opacity = Slide(0, 100, Settings.BackgroundOpacity, "{0}%", value => Change(s => s with { BackgroundOpacity = value }));
        var opacityCard = Card(
            "Opacidade do fundo",
            "Quanto o fundo deixa ver o que está atrás. O tema Transparente ignora este valor.",
            opacity);

        var outline = Toggle(Settings.Outline, on => Change(s => s with { Outline = on }));

        // Copying the corners of the island only exists with Start11. With another taskbar the box has the
        // radius of the slider, which starts square.
        if (Settings.Radius >= 0)
            _manualRadius = Settings.Radius;
        var radius = Slide(0, 16, Settings.Radius >= 0 ? Settings.Radius : start11 ? _manualRadius : 0, "{0}", value =>
        {
            _manualRadius = value;
            Change(s => s with { Radius = value });
        });
        radius.IsEnabled = !start11 || Settings.Radius >= 0;

        var scale = Slide(MinTextPx, MaxTextPx, TextPx(Settings.TextScale), "{0} px",
            value => Change(s => s with { TextScale = TextScaleOf(value) }));
        var thickness = Slide(2, 14, Settings.BarThickness, "{0} px", value => Change(s => s with { BarThickness = value }));

        var outlineCard = Card("Contorno", "Linha à volta da caixa. A cor escolhe-se em Cores.", outline);
        void UpdateTheme()
        {
            bool follows = theme.SelectedIndex == (int)BarTheme.Start11;
            opacityCard.IsEnabled = !follows && theme.SelectedIndex != (int)BarTheme.Transparent;
            outlineCard.IsEnabled = !follows;
        }
        theme.SelectionChanged += (_, _) => UpdateTheme();
        UpdateTheme();

        string note = kind switch
        {
            _ when IslandActive => "Aspecto geral das barras, na ilha e fora dela. O que é só da ilha está em Estilo ilha.",
            _ => "Aspecto das barras integradas, flutuantes e dos indicadores circulares.",
        };
        string themeText = start11
            ? "Automático usa uma caixa escura ou o estilo da ilha ao flutuar. Seguir o Start11 deixa o fundo e o contorno a cargo do Start11."
            : "Automático e Escuro: caixa escura. Transparente: sem fundo, só o texto e as barras.";
        var corners = new List<Control>();
        if (start11)
            corners.Add(Card("Raio dos cantos", "Em pixels. Só vale com \"Copiar cantos da ilha\" desligado, em Estilo ilha.", radius));
        else
            corners.Add(Card("Raio dos cantos", "Em pixels, na caixa atrás das barras. Zero são cantos retos.", radius));

        var background = new List<Control>
        {
            Group("Fundo e cantos"),
            InfoBar("Estilo ilha activo",
                "O fundo e os cantos só se aplicam quando a aplicação passa ao modo flutuante. Enquanto estão na barra de tarefas, a ilha manda.",
                () => IslandActive),
        };
        background.Add(Card("Tema", themeText, theme));
        background.Add(opacityCard);
        background.Add(outlineCard);
        background.AddRange(corners);

        return Page(
            [
                Note(note),
                .. background,
                Group("Texto e barras"),
                Card("Tamanho do texto", "Altura do texto, em pixels.", scale),
                ColorCard("Cor do texto", "Os nomes dos grupos e as percentagens. Repor usa a cor original.",
                    s => s.TextColor, (s, c) => s with { TextColor = c }, Palette.Text),
                Card("Espessura das barras", "Altura das barras de progresso.", thickness),
                PaddingGroup(),
            ]);
    }

    /// <summary>The island style is on and the taskbar has one, so the bars are only a box while they float.</summary>
    private bool IslandActive => Settings.UseIsland && (StartIslands || _advice.Recommended);

    /// <summary>The margins are one setting for every box, so they live in Aspecto geral. The island page points there.</summary>
    private Control MarginsShortcut()
    {
        var open = new Button { Content = "Abrir em Aspecto geral" };
        open.Click += (_, _) =>
        {
            int index = _pages.FindIndex(page => page.Name == AppearancePageName);
            if (index >= 0)
                _sections.SelectedIndex = index;
        };
        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(Group("Margens internas"));
        panel.Children.Add(Card("Margens internas",
            $"Esquerda {Settings.PaddingLeft} px, direita {Settings.PaddingRight} px. Valem para a ilha e para as outras barras.", open));
        return panel;
    }

    // The inner margins are the same for every island and box, with Start11, Windhawk or the plain taskbar.
    // Linked, one slider moves both sides so the text sits symmetric. Unlinked, each side has its own.
    private Control PaddingGroup()
    {
        var left = Slide(0, 32, Settings.PaddingLeft, "{0} px", value => Change(s => s with { PaddingLeft = value }));
        var right = Slide(0, 32, Settings.PaddingRight, "{0} px", value => Change(s => s with { PaddingRight = value }));
        var both = Slide(0, 32, Settings.PaddingLeft, "{0} px",
            value => Change(s => s with { PaddingLeft = value, PaddingRight = value }));

        var bothCard = Card("Esquerda e direita",
            "Entre o bordo da caixa e o texto. Aplica-se a todas as ilhas e barras.", both);
        var leftCard = Card("Esquerda", "Entre o bordo esquerdo da caixa e os nomes.", left);
        var rightCard = Card("Direita", "Entre as percentagens e o bordo direito da caixa.", right);

        void Show(bool linked)
        {
            bothCard.IsVisible = linked;
            leftCard.IsVisible = rightCard.IsVisible = !linked;
        }

        var sync = Toggle(Settings.PaddingLinked, on =>
        {
            // Linking makes both sides the left one; unlinking starts each slider from the value in use.
            if (on)
            {
                int value = Settings.PaddingLeft;
                Change(s => s with { PaddingLinked = true, PaddingLeft = value, PaddingRight = value });
                ((Slider)both.Children[0]).Value = value;
            }
            else
            {
                Change(s => s with { PaddingLinked = false });
                ((Slider)left.Children[0]).Value = Settings.PaddingLeft;
                ((Slider)right.Children[0]).Value = Settings.PaddingRight;
            }

            Show(on);
        });
        Show(Settings.PaddingLinked);

        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(Group("Margens internas"));
        panel.Children.Add(Card("Sincronizar esquerda e direita",
            "Os dois lados ficam iguais, para o texto ficar simétrico na caixa.", sync));
        panel.Children.Add(bothCard);
        panel.Children.Add(leftCard);
        panel.Children.Add(rightCard);
        return panel;
    }

    /// <summary>Where there are no bars of ours to preview: how the GNOME Shell extension draws them in the taskbar.</summary>
    private Control PanelAppearancePage()
    {
        var scale = Slide(AppSettings.MinTextScale, AppSettings.MaxTextScale, Settings.TextScale, "{0}%",
            value => Change(s => s with { TextScale = value }));
        var spacing = Slide(0, 16, Settings.BarSpacing, "{0} px", value => Change(s => s with { BarSpacing = value }));

        return Page(
            Note("Vale para as barras que a extensão do GNOME Shell desenha na barra de tarefas do Zorin."),
            Card("Tamanho do texto", "Em relação ao tamanho normal. As barras seguem a altura da barra de tarefas.", scale),
            Card("Espaço entre as barras", "Em pixels. Se a barra de tarefas for baixa, o espaço encolhe para as duas barras caberem.", spacing),
            ColorCard("Cor do texto", "Os nomes das pools e as percentagens. Vazio é a cor original.", s => s.TextColor, (s, c) => s with { TextColor = c }, Palette.Text));
    }

    private Control ColorsPage()
    {
        bool follows = Kind == TaskbarKind.Start11 && Settings.Theme == BarTheme.Start11;
        var border = ColorCard("Contorno", follows ? "O Start11 controla o contorno." :
            Settings.Outline ? "Aplica-se fora da ilha, quando há contorno próprio." : "Activa o contorno em Aspecto geral.",
            s => s.OutlineColor, (s, c) => s with { OutlineColor = c }, Palette.Border);
        border.IsEnabled = Settings.Outline && !follows;
        return Page(
            Note("Selecciona uma amostra ou escreve uma cor em #RRGGBB. Repor recupera a cor original."),
            Group("Texto"),
            ColorCard("Texto secundário", "As mensagens de estado, como \"A ler…\" ou \"Abre o Cursor\".", s => s.MutedColor, (s, c) => s with { MutedColor = c }, Palette.Muted),
            Group("Barras e alertas"),
            ColorCard("Cursor Models", "A barra do pool Cursor.", s => s.CursorColor, (s, c) => s with { CursorColor = c }, Palette.CursorPool),
            ColorCard("Other Models", "A barra do pool Other.", s => s.OtherColor, (s, c) => s with { OtherColor = c }, Palette.OtherPool),
            ColorCard("Aviso", "A barra quando passa do limiar de aviso.", s => s.WarnColor, (s, c) => s with { WarnColor = c }, Palette.Warn),
            ColorCard("Crítico", "A barra e o texto quando passa do limiar crítico.", s => s.HotColor, (s, c) => s with { HotColor = c }, Palette.Hot),
            Group("Caixa"),
            border,
            ResetButton("Repor as cores", () => Change(s => s with
            {
                MutedColor = null, CursorColor = null, OtherColor = null,
                WarnColor = null, HotColor = null, OutlineColor = null,
            })));
    }

    private Control UsagePage()
    {
        var refresh = Combo(
            ["De 1 em 1 minuto", "De 3 em 3 minutos", "De 5 em 5 minutos", "De 10 em 10 minutos"],
            Array.IndexOf(RefreshChoices, Settings.RefreshMinutes) is var found and >= 0 ? found : 1,
            index => Change(s => s with { RefreshMinutes = RefreshChoices[index] }));

        var cards = new List<Control>
        {
            Card("Actualizar a utilização", "Com que frequência a app lê a quota ao Cursor. Também podes actualizar a partir do menu.", refresh),
            // ExtraSpend: the ceiling that colours the minute graph. The graph replaces the summary, it is not inside it.
            Card("Tecto do consumo extra", "Em dólares. O gráfico do último minuto abre por cima das barras, em vez do resumo, e passa a aviso e a crítico à medida que o gasto extra de hoje se aproxima deste valor. Zero deixa o gráfico na cor normal.",
                Number(0, 500, Settings.ExtraCeiling, value => Change(s => s with { ExtraCeiling = value }))),
            Card("Tempo com o gráfico aberto", "Em minutos. Quando um consumo abre o gráfico sozinho, ele fica aberto este tempo depois do último consumo e fecha. Se abrires o gráfico no menu ou no resumo, fica aberto até o fechares.",
                Number(1, 60, Settings.ExtraKeepMinutes, value => Change(s => s with { ExtraKeepMinutes = value }))), // ExtraSpend
        };
        if (_bars)
        {
            cards.Add(Card("Aviso a partir de", "A barra muda para a cor de aviso quando a utilização chega a este valor.",
                Number(1, 98, Settings.WarnAt, value => Change(s => s with { WarnAt = value }))));
            cards.Add(Card("Crítico a partir de", "A barra e o texto ficam na cor crítica a partir deste valor.",
                Number(2, 100, Settings.HotAt, value => Change(s => s with { HotAt = value }))));
        }

        return Page(cards.ToArray());
    }

    private Control RingPage() => Page(
        Note("Os indicadores circulares substituem as barras automaticamente quando a barra de tarefas está à esquerda ou à direita do ecrã."),
        Card("Diâmetro máximo", "Os círculos encolhem para caber no espaço disponível.",
            Slide(24, 56, Settings.RingDiameter, "{0} px", value => Change(s => s with { RingDiameter = value }), width: 144)),
        Card("Espessura do anel", "A percentagem ajusta-se ao espaço dentro do anel.",
            Slide(2, 6, Settings.RingThickness, "{0} px", value => Change(s => s with { RingThickness = value }), width: 144)),
        ResetButton("Repor indicadores", () => Change(s => s with
        {
            RingDiameter = AppSettings.Default.RingDiameter, RingThickness = AppSettings.Default.RingThickness,
        })));

    private Control FloatingPage() => Page(FloatingCards(Kind == TaskbarKind.Start11 && Settings.UseIsland && StartIslands && !_advice.Vertical));

    /// <summary>
    /// With Start11 the bars also float when its islands leave them no room. With any other taskbar they
    /// float only while the taskbar of Windows 11 is auto-hidden.
    /// </summary>
    private Control[] FloatingCards(bool start11)
    {
        // Hidden means the user turned the floating bars off. The other choices only apply while they are on.
        bool on = _hooks.FloatingHidden?.IsChecked?.Invoke() != true;

        var faded = Slide(10, 90, Settings.FadedOpacity, "{0}%", value => Change(s => s with { FadedOpacity = value }));
        var opacity = Card("Opacidade em repouso", "Quanto se veem as barras flutuantes enquanto o rato não está por cima.", faded);
        opacity.IsEnabled = on;

        Border? position = null;
        if (_hooks.ResetFloatingPosition is { } reset)
        {
            var button = new Button { Content = "Repor posição", MinWidth = 120, HorizontalContentAlignment = HorizontalAlignment.Center };
            button.Click += (_, _) => reset();
            position = Card("Posição", "Volta a pôr as barras flutuantes no canto, imediatamente acima da barra de tarefas.", button);
            position.IsEnabled = on;
        }

        var glide = Card(
            "Transição suave",
            "As barras deslizam, em vez de saltarem, entre a barra de tarefas e a posição flutuante quando a barra de tarefas do Windows 11 se auto-oculta.",
            Toggle(Settings.GlideBars, on => Change(s => s with { GlideBars = on })));
        glide.IsEnabled = on;

        var cards = new List<Control>();
        if (_hooks.FloatingHidden is { } hidden)
        {
            var toggle = FloatingToggle(hidden, enabled =>
            {
                opacity.IsEnabled = enabled;
                glide.IsEnabled = enabled;
                if (position is not null)
                    position.IsEnabled = enabled;
            });
            cards.Add(Card(
                "Barras flutuantes",
                start11
                    ? "Quando a ilha das janelas ocupa o espaço, ou, no Windows 11, a barra de tarefas se auto-oculta, as barras flutuam. Desligado, escondem-se."
                    : "Quando a barra de tarefas do Windows 11 se auto-oculta, as barras flutuam junto ao bordo do ecrã. Desligado, escondem-se com ela.",
                toggle));
        }

        cards.Add(opacity);
        cards.Add(glide);
        if (position is not null)
            cards.Add(position);
        cards.Add(FloatingLookGroup());
        return cards.ToArray();
    }

    /// <summary>
    /// Floating bars use the text and bars of Aspecto geral. A switch gives them their own, and only then does the
    /// group with the three settings show. Switching on starts from what the general ones are, so nothing jumps.
    /// </summary>
    private Control FloatingLookGroup()
    {
        bool copying = false;
        var scale = Slide(MinTextPx, MaxTextPx, TextPx(Settings.FloatingTextScale), "{0} px", value =>
        {
            if (!copying)
                Change(s => s with { FloatingTextScale = TextScaleOf(value) });
        });
        var thickness = Slide(2, 14, Settings.FloatingBarThickness, "{0} px",
            value => Change(s => s with { FloatingBarThickness = value }));

        var group = new StackPanel { Spacing = 6, IsVisible = Settings.FloatingCustom };
        group.Children.Add(Group("Texto e barras flutuantes"));
        group.Children.Add(Card("Tamanho do texto", "Altura do texto, só nas barras flutuantes.", scale));
        group.Children.Add(Card("Cor do texto", "Repor usa a cor do texto de Aspecto geral.",
            ColorField(s => s.FloatingTextColor, (s, c) => s with { FloatingTextColor = c },
                () => BarStyle.ColorOf(Settings.TextColor) ?? Palette.Text.Color)));
        group.Children.Add(Card("Espessura das barras", "Altura das barras de progresso, só nas barras flutuantes.", thickness));

        var custom = Toggle(Settings.FloatingCustom, on =>
        {
            if (on)
            {
                var general = Settings;
                Change(s => s with
                {
                    FloatingCustom = true,
                    FloatingTextScale = general.TextScale,
                    FloatingTextColor = null,
                    FloatingBarThickness = general.BarThickness,
                });
                copying = true;
                ((Slider)scale.Children[0]).Value = TextPx(general.TextScale);
                ((Slider)thickness.Children[0]).Value = general.BarThickness;
                copying = false;
            }
            else
            {
                Change(s => s with { FloatingCustom = false });
            }

            group.IsVisible = on;
        });

        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(Card("Personalizar texto, cor e espessura",
            "Dá às barras flutuantes um aspecto diferente do de Aspecto geral. Desligado, usam o mesmo.", custom));
        panel.Children.Add(group);
        return panel;
    }

    /// <summary>Which taskbar this is. The other sections follow it, so the choice is the first thing in the panel.</summary>
    private Control TaskbarPage()
    {
        var kind = Kind;
        var taskbar = Combo(
            [TaskbarSetup.Name(TaskbarKind.Windows), TaskbarSetup.Name(TaskbarKind.Start11), TaskbarSetup.Name(TaskbarKind.Windhawk)],
            (int)kind,
            index =>
            {
                if (index == (int)Kind && Settings.Taskbar is not null)
                    return;
                Change(s => s with { Taskbar = (TaskbarKind)index });
                // The sections follow the taskbar. Rebuilt after this handler, which belongs to the page being replaced.
                Dispatcher.UIThread.Post(() =>
                {
                    BuildPages(TaskbarPageName);
                    ShowPage();
                });
            });

        var pools = Combo(["As duas", "Só Cursor Models", "Só Other Models"], (int)Settings.Pools,
            index => Change(s => s with { Pools = (PoolView)index }));
        return Page(
            Card(
                "Modo",
                Settings.Taskbar is null
                    ? "Ainda não escolheste: está seleccionada a que a app encontrou instalada."
                    : "Escolhe a barra de tarefas que usas.",
                taskbar),
            kind == TaskbarKind.Windows ? Note(_advice.Detail) : IslandPreference(),
            Group("Conteúdo em todos os modos"),
            Card("Barras visíveis", "Escolhe os grupos de modelos a acompanhar.", pools),
            Card("Mostrar o que resta", "Mostra a quota disponível em vez da quota usada.",
                Toggle(Settings.ShowRemaining, on => Change(s => s with { ShowRemaining = on }))));
    }

    /// <summary>
    /// The floating-bars switch. The menu entry is "hide", so the switch is on when they are not hidden.
    /// </summary>
    private static ToggleSwitch FloatingToggle(MenuEntry hidden, Action<bool> changed)
    {
        bool Shown() => hidden.IsChecked?.Invoke() != true;
        var toggle = new ToggleSwitch { IsChecked = Shown(), OnContent = "Ligado", OffContent = "Desligado" };
        toggle.IsCheckedChanged += (_, _) =>
        {
            bool wanted = toggle.IsChecked == true;
            if (Shown() != wanted)
                hidden.Run();
            bool actual = Shown();
            if (actual != wanted)
                toggle.IsChecked = actual;
            changed(actual);
        };
        return toggle;
    }

    private Control GeneralPage()
    {
        var cards = new List<Control>();
        if (_hooks.Startup is { } startup)
            cards.Add(Card(startup.Label, "Abre o CursorMeter quando inicias sessão.", EntryToggle(startup)));
        if (_bars)
        {
            cards.Add(Card(
                "Esconder em ecrã inteiro",
                "Esconde as barras enquanto um jogo, um vídeo ou outra aplicação ocupa o ecrã todo e a barra de tarefas desaparece. Voltam quando a aplicação sai do ecrã inteiro.",
                Toggle(Settings.HideInFullscreen, on => Change(s => s with { HideInFullscreen = on }))));
        }
        cards.Add(Card("Ficheiro das definições", SettingsStore.FilePath, new TextBlock()));
        cards.Add(ResetButton("Repor todas as definições", () => SettingsStore.Reset()));
        return Page(cards.ToArray());
    }

    // ---- building blocks -------------------------------------------------------------------

    private static readonly int[] RefreshChoices = [1, 3, 5, 10];

    private static TextBlock Group(string title) => new()
    {
        Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold,
        Foreground = Solid("#8CD9D2"), Margin = new Thickness(2, 10, 0, 3),
    };

    private static Control Page(params Control[] cards)
    {
        var panel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 12, 0) };
        foreach (var card in cards)
            panel.Children.Add(card);
        return panel;
    }

    private Control IslandPreference()
    {
        if (!_advice.Recommended && !StartIslands && _windhawk is null)
            return Note(_advice.Detail);
        return Card(_advice.Recommended ? "Estilo ilha (recomendado)" : "Usar ilha quando disponível",
            _advice.Detail, Toggle(Settings.UseIsland, on => Change(s => s with { UseIsland = on })));
    }

    /// <summary>
    /// A highlighted notice, like the InfoBar of WinUI: an accent strip, an icon, a title and a text.
    /// It is only there while <paramref name="active"/> is true, and follows the settings while the page is open.
    /// </summary>
    private Control InfoBar(string title, string text, Func<bool> active)
    {
        var accent = Solid("#8CD9D2");
        var icon = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
            Background = accent, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 12, 0),
            Child = new TextBlock
            {
                Text = "i", FontWeight = FontWeight.Bold, FontSize = 13, Foreground = Solid("#14201F"),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var words = new StackPanel { Spacing = 2 };
        words.Children.Add(new TextBlock { Text = title, Foreground = TitleText, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        words.Children.Add(new TextBlock { Text = text, Foreground = TitleText, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(words, 1);
        row.Children.Add(icon);
        row.Children.Add(words);

        var bar = new Border
        {
            Background = Solid("#268CD9D2"),
            BorderBrush = accent,
            BorderThickness = new Thickness(4, 1, 1, 1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 12, 16, 12),
            Margin = new Thickness(0, 2, 0, 6),
            Child = row,
            IsVisible = active(),
        };
        void Refresh(object? sender, EventArgs e) => bar.IsVisible = active();
        bar.AttachedToVisualTree += (_, _) =>
        {
            SettingsStore.Changed += Refresh;
            Activated += Refresh;
        };
        bar.DetachedFromVisualTree += (_, _) =>
        {
            SettingsStore.Changed -= Refresh;
            Activated -= Refresh;
        };
        return bar;
    }

    private static Control Note(string text) => new TextBlock
    {
        Text = text,
        Foreground = SecondaryText,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 0, 0, 8),
    };

    /// <param name="footer">Shown inside the card, under the title and the control, across its full width.</param>
    private static Border Card(string title, string? description, Control control, Control? footer = null, Control? belowDescription = null)
    {
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, Foreground = TitleText, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrEmpty(description))
            text.Children.Add(new TextBlock
            {
                Text = description,
                Foreground = description.StartsWith("Aviso:", StringComparison.Ordinal) ? WarningText : SecondaryText,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
            });

        if (belowDescription is not null)
            text.Children.Add(belowDescription);

        control.VerticalAlignment = VerticalAlignment.Center;
        control.Margin = new Thickness(18, 0, 0, 0);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(text, 0);
        Grid.SetColumn(control, 1);
        grid.Children.Add(text);
        grid.Children.Add(control);
        if (footer is not null)
        {
            grid.RowDefinitions = new RowDefinitions("Auto,Auto");
            footer.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(footer, 1);
            Grid.SetColumnSpan(footer, 2);
            grid.Children.Add(footer);
        }

        return new Border
        {
            Background = CardFill,
            BorderBrush = CardEdge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 12),
            Child = grid,
        };
    }

    private static ComboBox Combo(string[] options, int selected, Action<int> changed)
    {
        var combo = new ComboBox { Width = 210, ItemsSource = options, SelectedIndex = Math.Clamp(selected, 0, options.Length - 1) };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0)
                changed(combo.SelectedIndex);
        };
        return combo;
    }

    private static ToggleSwitch Toggle(bool on, Action<bool> changed)
    {
        var toggle = new ToggleSwitch { IsChecked = on, OnContent = "Ligado", OffContent = "Desligado" };
        toggle.IsCheckedChanged += (_, _) => changed(toggle.IsChecked == true);
        return toggle;
    }

    /// <summary>A switch for something kept outside the settings file, such as the startup shortcut.</summary>
    private static ToggleSwitch EntryToggle(MenuEntry entry)
    {
        var toggle = new ToggleSwitch { IsChecked = entry.IsChecked?.Invoke() == true, OnContent = "Ligado", OffContent = "Desligado" };
        toggle.IsCheckedChanged += (_, _) =>
        {
            bool wanted = toggle.IsChecked == true;
            if ((entry.IsChecked?.Invoke() == true) != wanted)
                entry.Run();
            bool actual = entry.IsChecked?.Invoke() == true;
            if (actual != wanted)
                toggle.IsChecked = actual;
        };
        return toggle;
    }

    // O tamanho do texto guarda-se em percentagem (a página do painel Linux usa o mesmo valor), mas mostra-se em pixels.
    // O tamanho normal (100 %) é 32/3 px e aparece como 11 px.
    private const int NormalTextPx = 11;
    private const int MinTextPx = 9;
    private const int MaxTextPx = 14;

    private static int TextPx(int scale) =>
        Math.Clamp((int)Math.Round(BarStyle.BaseTextSize * scale / 100d), MinTextPx, MaxTextPx);

    private static int TextScaleOf(int px) => px == NormalTextPx
        ? 100
        : Math.Clamp((int)Math.Round(px * 100d / BarStyle.BaseTextSize), AppSettings.MinTextScale, AppSettings.MaxTextScale);

    private static StackPanel Slide(int min, int max, int value, string format, Action<int> changed, double width = 200)
    {
        var label = new TextBlock
        {
            Width = 46,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = SecondaryText,
            Text = string.Format(CultureInfo.CurrentCulture, format, value),
        };
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            Width = width,
            SmallChange = 1,
            LargeChange = 5,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        slider.ValueChanged += (_, e) =>
        {
            int next = (int)Math.Round(e.NewValue);
            label.Text = string.Format(CultureInfo.CurrentCulture, format, next);
            changed(next);
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(slider);
        row.Children.Add(label);
        return row;
    }

    private static NumericUpDown Number(int min, int max, int value, Action<int> changed)
    {
        var box = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            Increment = 1,
            FormatString = "0",
            Width = 130,
        };
        box.ValueChanged += (_, e) =>
        {
            if (e.NewValue is { } number)
                changed((int)number);
        };
        return box;
    }

    private Border ColorCard(
        string title,
        string description,
        Func<AppSettings, string?> get,
        Func<AppSettings, string?, AppSettings> set,
        IImmutableSolidColorBrush fallback)
        => Card(title, description, ColorField(get, set, () => fallback.Color));

    private Control ColorField(Func<AppSettings, string?> get, Func<AppSettings, string?, AppSettings> set, Func<Color> fallback)
    {
        string fallbackHex = Hex(fallback());
        var current = get(Settings);
        var syncing = false;

        var swatch = new Button
        {
            Width = 34,
            Height = 26,
            Padding = new Thickness(0),
            BorderBrush = CardEdge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
        };
        var box = new TextBox { Width = 100, Watermark = fallbackHex, MaxLength = 7, Text = current ?? "" };
        var clear = new Button { Content = "Repor", MinWidth = 64, HorizontalContentAlignment = HorizontalAlignment.Center };
        var picker = new ColorView { IsAlphaEnabled = false, IsAlphaVisible = false };
        swatch.Flyout = new Flyout { Content = picker };

        void Show(string? hex)
        {
            var color = BarStyle.ColorOf(hex) ?? fallback();
            box.Watermark = Hex(fallback());
            swatch.Background = new SolidColorBrush(color);
            syncing = true;
            picker.Color = color;
            box.Text = hex ?? "";
            syncing = false;
        }

        void Save(string? hex)
        {
            Change(s => set(s, hex));
            UpdatePreview();
        }

        picker.ColorChanged += (_, e) =>
        {
            if (syncing)
                return;
            string hex = Hex(e.NewColor);
            swatch.Background = new SolidColorBrush(Color.FromRgb(e.NewColor.R, e.NewColor.G, e.NewColor.B));
            syncing = true;
            box.Text = hex;
            syncing = false;
            Save(hex);
        };
        box.TextChanged += (_, _) =>
        {
            if (syncing)
                return;
            var text = box.Text ?? "";
            if (text.Length == 0)
            {
                Show(null);
                Save(null);
            }
            else if (AppSettings.NormalizeColor(text) is { } hex)
            {
                var color = BarStyle.ColorOf(hex) ?? fallback();
                swatch.Background = new SolidColorBrush(color);
                syncing = true;
                picker.Color = color;
                syncing = false;
                Save(hex);
            }
        };
        clear.Click += (_, _) =>
        {
            Show(null);
            Save(null);
        };

        Show(current);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        void RefreshFallback(object? sender, EventArgs e)
        {
            if (get(Settings) is null && box.Watermark != Hex(fallback()))
                Show(null);
        }
        row.AttachedToVisualTree += (_, _) => SettingsStore.Changed += RefreshFallback;
        row.DetachedFromVisualTree += (_, _) => SettingsStore.Changed -= RefreshFallback;
        row.Children.Add(swatch);
        row.Children.Add(box);
        row.Children.Add(clear);
        return row;
    }

    private Control ResetButton(string text, Action reset)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) =>
        {
            reset();
            ShowPage();
        };
        return button;
    }

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
