using System.Globalization;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>ShipmentStatus to the badge colour (the colours are resources: "StatusInTransit", ...).</summary>
public sealed class StatusToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = $"Status{(value is ShipmentStatus status ? status : ShipmentStatus.Created)}";
        return Application.Current?.Resources.TryGetValue(key, out var color) == true && color is Color c ? c : Colors.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>ShipmentStatus to its display text ("OutForDelivery" becomes "Out for delivery").</summary>
public sealed class StatusToTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ShipmentStatus status ? ShipmentStatusText.For(status) : string.Empty;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>true becomes false and the other way round.</summary>
public sealed class InvertedBoolConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>A string that has text becomes true (used to show an error label only when there is an error).</summary>
public sealed class StringNotEmptyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A date to local time, for example "19 Dec 2026 14:30". Missing values show a dash.</summary>
public sealed class LocalDateTimeConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DateTimeOffset date => date.ToLocalTime().ToString("dd MMM yyyy HH:mm", culture),
        _ => "-",
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Empty or missing text shows a dash.</summary>
public sealed class DashIfEmptyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? s : "-";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Turns the SelectionChanged event of a CollectionView into the item that was picked (null when the selection is cleared).</summary>
public sealed class SelectionChangedToItemConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is SelectionChangedEventArgs args ? args.CurrentSelection.FirstOrDefault() : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A saved photo path becomes an image; no path, or a file that is gone, shows a grey camera placeholder.</summary>
public sealed class PhotoPathToImageSourceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string path && !string.IsNullOrWhiteSpace(path) && File.Exists(path)
            ? ImageSource.FromFile(path)
            : ImageSource.FromFile("icon_photo.png");

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A position becomes "18.5204° N, 73.8567° E" (four decimals, about 10 metres, which is as exact as a phone GPS).</summary>
public sealed class CoordinatesConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not GeoPoint point)
        {
            return "-";
        }

        var north = point.Latitude >= 0 ? "N" : "S";
        var east = point.Longitude >= 0 ? "E" : "W";
        return string.Create(CultureInfo.InvariantCulture, $"{Math.Abs(point.Latitude):F4}° {north}, {Math.Abs(point.Longitude):F4}° {east}");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Metres become "850 m" below one kilometre and "2.4 km" from there.</summary>
public sealed class DistanceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double metres ? Format(metres, culture) : "-";

    public static string Format(double metres, CultureInfo culture)
    {
        if (double.IsNaN(metres) || double.IsInfinity(metres))
        {
            return "-";
        }

        return metres < 1000
            ? string.Create(culture, $"{Math.Round(metres):F0} m")
            : string.Create(culture, $"{metres / 1000:F1} km");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>The state of a CSV row becomes a colour: green for ready or imported, red for invalid or failed, and so on.</summary>
public sealed class CsvRowStateToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value switch
        {
            CsvRowState.Valid or CsvRowState.Imported => "StatusDelivered",
            CsvRowState.Invalid or CsvRowState.Failed => "StatusFailed",
            CsvRowState.Importing => "StatusPickedUp",
            _ => "StatusCreated",
        };
        return Application.Current?.Resources.TryGetValue(key, out var color) == true && color is Color c ? c : Colors.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// The number of parcels scanned into a bag becomes a warning colour: normal until the bag is nearly full,
/// amber from 80 percent of the limit set in Settings, and red when the bag is full.
/// </summary>
public sealed class BagCountToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var limit = Math.Max(1, AppSettings.BagLimit);
        var key = value is int count
            ? count >= limit ? "Danger" : count >= limit * 0.8 ? "Accent" : "TextPrimary"
            : "TextPrimary";
        return Application.Current?.Resources.TryGetValue(key, out var color) == true && color is Color c ? c : Colors.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
