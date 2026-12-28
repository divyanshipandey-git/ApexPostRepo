namespace ApexPost.Branch.Helpers;

/// <summary>
/// Numbers that several screens share, in one place. XAML reads them with <c>{x:Static helpers:AppConstants.CaptionFontSize}</c>
/// and C# with <c>AppConstants.PageSize</c>, so a size or a limit is changed once.
/// </summary>
public static class AppConstants
{
    /// <summary>Shipments per page in the list (and the page size sent to the API).</summary>
    public const int PageSize = 8;

    /// <summary>Seconds before an API call is given up and reported as "can't reach the server".</summary>
    public const int ApiTimeoutSeconds = 15;

    /// <summary>Small caption text: the hero caption and the filter-chip labels.</summary>
    public const double CaptionFontSize = 12;

    public const double ChipFontSize = 13;

    /// <summary>The longest side of a counter photo in pixels, and its JPEG quality. See DECISIONS.md (D2).</summary>
    public const int PhotoMaxDimension = 1280;

    public const int PhotoQuality = 75;

    /// <summary>Photos older than this many days are deleted when the app starts.</summary>
    public const int PhotoRetentionDays = 30;

    /// <summary>How long a GPS fix may take before the app gives up and says so, in seconds. See DECISIONS.md (D3).</summary>
    public const int GpsTimeoutSeconds = 15;

    /// <summary>The most rows one CSV import accepts. See DECISIONS.md (D5).</summary>
    public const int CsvMaxRows = 200;

    public const int DefaultBagLimit = 12;
    public const int MaxBagLimit = 50;
}
