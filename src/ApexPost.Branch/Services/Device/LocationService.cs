using ApexPost.Branch.Helpers;

namespace ApexPost.Branch.Services.Device;

/// <summary>One GPS reading and how long it took to get.</summary>
public sealed record LocationFix(double Latitude, double Longitude, double? AccuracyMeters, DateTimeOffset Timestamp, double Seconds);

/// <summary>
/// Reads the device position with an accuracy chosen in Settings and a timeout, so a missing signal gives a clear answer
/// instead of waiting for ever. The last known position is never used for a receive record: it can be hours old.
/// </summary>
public static class LocationService
{
    public static GeolocationAccuracy Accuracy => AppSettings.GpsAccuracy == GpsAccuracyChoice.High
        ? GeolocationAccuracy.Best
        : GeolocationAccuracy.Medium;

    /// <summary>Returns the fix, or null with <paramref name="problem"/> saying why there is none.</summary>
    public static async Task<(LocationFix? Fix, string? Problem)> GetFixAsync(CancellationToken cancellationToken = default)
    {
        var permission = await PermissionService.EnsureLocationAsync();
        if (permission != PermissionOutcome.Granted)
        {
            return (null, permission == PermissionOutcome.NotAvailable
                ? "Location is not available on this device."
                : "Location permission was not given.");
        }

        var started = DateTimeOffset.UtcNow;
        try
        {
            var request = new GeolocationRequest(Accuracy, TimeSpan.FromSeconds(AppConstants.GpsTimeoutSeconds));
            var location = await Geolocation.Default.GetLocationAsync(request, cancellationToken);
            if (location is null)
            {
                return (null, "No position was found. Move to a place with a clear view of the sky and try again.");
            }

            var seconds = (DateTimeOffset.UtcNow - started).TotalSeconds;
            return (new LocationFix(location.Latitude, location.Longitude, location.Accuracy, location.Timestamp, seconds), null);
        }
        catch (FeatureNotEnabledException)
        {
            return (null, "Location is switched off on this device. Turn it on and try again.");
        }
        catch (FeatureNotSupportedException)
        {
            return (null, "This device cannot give a location.");
        }
        catch (PermissionException)
        {
            return (null, "Location permission was not given.");
        }
        catch (OperationCanceledException)
        {
            return (null, "Getting the position was cancelled or took too long.");
        }
    }
}
