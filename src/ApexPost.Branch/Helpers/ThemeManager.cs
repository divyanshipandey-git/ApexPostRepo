namespace ApexPost.Branch.Helpers;

/// <summary>
/// Switches the light and dark themes at runtime. LightTheme.xaml and DarkTheme.xaml hold the same keys; styles use
/// {DynamicResource}. Apply copies the chosen theme's values into Application.Resources key by key: setting an existing
/// key raises a change for exactly that key, so every open screen (also the ones that are not visible, and controls
/// inside lists) repaints. Only the on/off choice is stored (in Preferences); nothing sensitive.
/// </summary>
public static class ThemeManager
{
    private const string PreferenceKey = "branch.dark-theme";

    public static bool IsDark => Preferences.Default.Get(PreferenceKey, false);

    public static void Apply(bool dark)
    {
        Preferences.Default.Set(PreferenceKey, dark);

        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        ResourceDictionary source = dark ? new DarkTheme() : new LightTheme();
        foreach (var entry in source)
        {
            app.Resources[entry.Key] = entry.Value;
        }

        UpdateShellIconColor(dark);

        // Also tell the OS-drawn parts (status bar, system dialogs) which theme the app uses.
        app.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;
    }

    /// <summary>
    /// On Windows the flyout (hamburger) icon is drawn in the window title bar, which follows the system colour, not the navy
    /// app bar; on Android it sits on the navy bar. So the icon is white on Android and follows the theme text colour on Windows.
    /// </summary>
    public static void UpdateShellIconColor(bool dark, Shell? target = null)
    {
        var color = DeviceInfo.Platform == DevicePlatform.WinUI
            ? (dark ? Colors.White : Color.FromArgb("#0F172A"))
            : Colors.White;

        var shell = target ?? Shell.Current;
        if (shell is not null)
        {
            Shell.SetForegroundColor(shell, color);
        }
    }
}
