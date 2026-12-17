using System.Runtime.Versioning;
using Microsoft.Win32;

namespace CursorMeter.App.Windows;

internal readonly record struct IslandAdvice(bool Recommended, string Detail, bool Vertical = false, WindhawkWidthLimit? WidthLimit = null);

/// <summary>
/// Which taskbar the user has. Only the user knows for sure, so the app asks the first time it starts;
/// what it finds on the computer is the answer it offers.
/// </summary>
internal static class TaskbarSetup
{
    private const string Start11Key = @"Software\Stardock\Start8";

    /// <summary>The taskbar that looks likeliest from what is installed. Windhawk wins: the mod replaces what Start11 did.</summary>
    public static TaskbarKind Suggest()
    {
        if (!OperatingSystem.IsWindows())
            return TaskbarKind.Windows;
        if (WindhawkTheme.Current() is not null)
            return TaskbarKind.Windhawk;
        return Start11Installed() ? TaskbarKind.Start11 : TaskbarKind.Windows;
    }

    public static string Name(TaskbarKind kind) => kind switch
    {
        TaskbarKind.Start11 => "Start11",
        TaskbarKind.Windhawk => "Windhawk",
        _ => "Windows",
    };

    /// <summary>Said under each choice, so the user can tell which one is theirs.</summary>
    public static string Describe(TaskbarKind kind) => kind switch
    {
        TaskbarKind.Start11 => "Barra personalizada pelo Start11. A versão 3 suporta o estilo ilha.",
        TaskbarKind.Windhawk => "Barra personalizada com mods do Windhawk, como o Adaptive Taskbar Island.",
        _ => "A barra de tarefas do Windows sem programas que a alterem. As barras ficam na barra, junto à área de notificação.",
    };

    [SupportedOSPlatform("windows")]
    private static bool Start11Installed()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(Start11Key);
            return key is not null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
