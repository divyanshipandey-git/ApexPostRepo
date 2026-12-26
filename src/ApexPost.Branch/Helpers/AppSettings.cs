namespace ApexPost.Branch.Helpers;

public enum ThemeMode
{
    System,
    Light,
    Dark,
}

public enum GpsAccuracyChoice
{
    Medium,
    High,
}

/// <summary>The options chosen in Settings, remembered with Preferences so they survive a restart.</summary>
public static class AppSettings
{
    private const string ThemeKey = "branch.theme-mode";
    private const string LegacyDarkKey = "branch.dark-theme";
    private const string BagLimitKey = "branch.bag-limit";
    private const string GpsAccuracyKey = "branch.gps-accuracy";

    public static ThemeMode ThemeMode
    {
        get
        {
            if (Preferences.Default.ContainsKey(ThemeKey))
            {
                return (ThemeMode)Preferences.Default.Get(ThemeKey, (int)ThemeMode.System);
            }

            // An earlier version stored a plain dark/light switch; keep that choice.
            return Preferences.Default.ContainsKey(LegacyDarkKey) && Preferences.Default.Get(LegacyDarkKey, false)
                ? ThemeMode.Dark
                : ThemeMode.System;
        }
        set => Preferences.Default.Set(ThemeKey, (int)value);
    }

    public static int BagLimit
    {
        get => Math.Clamp(Preferences.Default.Get(BagLimitKey, AppConstants.DefaultBagLimit), 1, AppConstants.MaxBagLimit);
        set => Preferences.Default.Set(BagLimitKey, Math.Clamp(value, 1, AppConstants.MaxBagLimit));
    }

    public static GpsAccuracyChoice GpsAccuracy
    {
        get => (GpsAccuracyChoice)Preferences.Default.Get(GpsAccuracyKey, (int)GpsAccuracyChoice.Medium);
        set => Preferences.Default.Set(GpsAccuracyKey, (int)value);
    }
}
