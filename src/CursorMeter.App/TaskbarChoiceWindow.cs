using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CursorMeter.App.Windows;

namespace CursorMeter.App;

/// <summary>
/// Asked the first time the app starts: which taskbar the bars sit in. The answer is kept in the
/// settings and can be changed in the taskbar section. Closing the window without
/// answering keeps nothing, so the question comes back at the next start.
/// </summary>
internal sealed class TaskbarChoiceWindow : Window
{
    private static readonly TaskbarKind[] Kinds = [TaskbarKind.Windows, TaskbarKind.Start11, TaskbarKind.Windhawk];

    private readonly List<RadioButton> _options = [];

    public TaskbarChoiceWindow(TaskbarKind suggested)
    {
        Title = "CursorMeter: a tua barra de tarefas";
        Icon = AppIcon.Create();
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.Parse("#181818"));
        FontSize = 13;
        Topmost = true;

        var panel = new StackPanel { Margin = new Thickness(24, 22, 24, 20), Spacing = 14 };
        panel.Children.Add(new TextBlock
        {
            Text = "Que barra de tarefas usas?",
            FontSize = 16,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#ECEAE2")),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Podes mudar o modo mais tarde em Definições > Barra de tarefas.",
            Foreground = new SolidColorBrush(Color.Parse("#B0ACA0")),
            TextWrapping = TextWrapping.Wrap,
        });

        var island = new CheckBox { Content = "Usar estilo ilha (recomendado)", IsChecked = SettingsStore.Current.UseIsland };
        var detail = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        void Recommend(TaskbarKind kind)
        {
            var advice = TaskbarEmbedder.CheckIsland(kind);
            island.IsVisible = advice.Recommended;
            detail.Text = advice.Detail;
        }
        foreach (var kind in Kinds)
        {
            var text = new StackPanel { Spacing = 2 };
            text.Children.Add(new TextBlock
            {
                Text = TaskbarSetup.Name(kind) + (kind == suggested ? "  (detectado)" : ""),
                FontWeight = FontWeight.SemiBold,
                Foreground = new SolidColorBrush(Color.Parse("#ECEAE2")),
            });
            text.Children.Add(new TextBlock
            {
                Text = TaskbarSetup.Describe(kind),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#B0ACA0")),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 430,
            });
            var option = new RadioButton
            {
                GroupName = "taskbar",
                IsChecked = kind == suggested,
                Content = text,
                Tag = kind,
                Padding = new Thickness(8, 6),
            };
            option.IsCheckedChanged += (_, _) =>
            {
                if (option.IsChecked == true)
                    Recommend(kind);
            };
            _options.Add(option);
            panel.Children.Add(option);
        }

        Recommend(suggested);
        panel.Children.Add(detail);
        panel.Children.Add(island);
        var accept = new Button
        {
            Content = "Continuar",
            MinWidth = 120,
            HorizontalAlignment = HorizontalAlignment.Right,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        accept.Classes.Add("accent");
        accept.Click += (_, _) =>
        {
            Choice = _options.FirstOrDefault(o => o.IsChecked == true)?.Tag as TaskbarKind?;
            UseIsland = island.IsVisible ? island.IsChecked == true : SettingsStore.Current.UseIsland;
            Close();
        };
        panel.Children.Add(accept);
        Content = panel;
        Opened += (_, _) => accept.Focus();
    }

    /// <summary>The taskbar chosen, or <c>null</c> when the window was closed without choosing.</summary>
    public TaskbarKind? Choice { get; private set; }
    public bool UseIsland { get; private set; }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
            Close();
    }
}
