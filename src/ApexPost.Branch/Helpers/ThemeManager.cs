namespace ApexPost.Branch.Helpers;

/// <summary>
/// Switches the light and dark themes at runtime. LightTheme.xaml and DarkTheme.xaml hold the same keys; styles use
/// {DynamicResource}. Apply copies the chosen theme's values into Application.Resources key by key: setting an existing
/// key raises a change for exactly that key, so every open screen (also the ones that are not visible, and controls
/// inside lists) repaints. The choice (System, Light or Dark) is stored in Preferences by <see cref="AppSettings"/>;
/// System follows the device theme and changes with it while the app runs.
/// </summary>
public static class ThemeManager
{
    private static bool _watching;

    /// <summary>True when the dark colours are showing now (the user's choice, or the device theme under System).</summary>
    public static bool IsDark => AppSettings.ThemeMode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => Application.Current?.RequestedTheme == AppTheme.Dark,
    };

    /// <summary>Called once at start-up: applies the stored choice and starts following the device theme.</summary>
    public static void Initialize()
    {
        var app = Application.Current;
        if (app is not null && !_watching)
        {
            _watching = true;
            app.RequestedThemeChanged += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
            {
                if (AppSettings.ThemeMode == ThemeMode.System)
                {
                    ApplyColors();
                }
            });
        }

        Apply(AppSettings.ThemeMode);
    }

    public static void Apply(ThemeMode mode)
    {
        AppSettings.ThemeMode = mode;

        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        // Unspecified hands the decision back to the device, which is what System means.
        app.UserAppTheme = mode switch
        {
            ThemeMode.Light => AppTheme.Light,
            ThemeMode.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        };

        ApplyColors();
    }

    private static void ApplyColors()
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var dark = IsDark;
        ResourceDictionary source = dark ? new DarkTheme() : new LightTheme();
        foreach (var entry in source)
        {
            app.Resources[entry.Key] = entry.Value;
        }

        UpdateShellIconColor(dark);
        UpdateStatusBar();
    }

    private static bool _onSignIn;

    /// <summary>
    /// Android only. The sign-in page has no navy app bar, so the status bar shows the page colour: its clock and icons must
    /// be dark on the light theme and white on the dark theme. Inside the Shell the bar sits on the navy app bar and stays white.
    /// </summary>
    public static void SetSignInPage(bool onSignIn)
    {
        _onSignIn = onSignIn;
        UpdateStatusBar();
    }

    private static void UpdateStatusBar()
    {
#if ANDROID
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            // On a cold start the activity's window may not exist yet when the sign-in page is shown, so wait for it.
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var window = Platform.CurrentActivity?.Window;
                if (window?.DecorView is not null)
                {
                    // Set it now and again shortly after: changing the OS theme (UserAppTheme) at start-up can reset the bar style.
                    foreach (var delay in new[] { 0, 400, 1200 })
                    {
                        await Task.Delay(delay);
                        var controller = AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView);
                        if (controller is not null)
                        {
                            controller.AppearanceLightStatusBars = _onSignIn && !IsDark;
                        }
                    }

                    return;
                }

                await Task.Delay(250);
            }
        });
#endif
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
