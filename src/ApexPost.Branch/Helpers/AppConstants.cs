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
}
