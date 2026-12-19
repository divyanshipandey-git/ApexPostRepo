namespace ApexPost.Branch.Helpers;

/// <summary>
/// Switches the light and dark themes at runtime. The two theme dictionaries (LightTheme.xaml, DarkTheme.xaml) have the
/// same keys; styles refer to them with {DynamicResource}, so swapping the dictionary updates every open screen at once.
/// Only the on/off choice is stored (in Preferences); nothing sensitive.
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

        var merged = app.Resources.MergedDictionaries;
        var current = merged.FirstOrDefault(dictionary => dictionary is LightTheme or DarkTheme);
        if (current is not null)
        {
            merged.Remove(current);
        }

        merged.Add(dark ? new DarkTheme() : new LightTheme());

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
