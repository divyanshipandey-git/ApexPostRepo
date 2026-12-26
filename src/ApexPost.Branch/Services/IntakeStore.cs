using System.Text.Json;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Keeps the counter intake records and their photos on the device, because the API has no endpoint for them.
/// Records are one JSON file in AppDataDirectory; photos are files in the "intake-photos" folder next to it.
/// Photos older than <see cref="AppConstants.PhotoRetentionDays"/> days are deleted when the app starts.
/// </summary>
public sealed class IntakeStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _recordsPath = Path.Combine(FileSystem.AppDataDirectory, "intake-records.json");

    public string PhotoFolder { get; } = Path.Combine(FileSystem.AppDataDirectory, "intake-photos");

    public string PhotoPath(string photoFile) => Path.Combine(PhotoFolder, photoFile);

    public async Task<IReadOnlyList<IntakeRecord>> ListAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return await ReadAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The newest record for a shipment, or null if it was never received on this device.</summary>
    public async Task<IntakeRecord?> GetAsync(string trackingNumber)
    {
        var all = await ListAsync();
        return all
            .Where(record => string.Equals(record.TrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.ReceivedAtUtc)
            .FirstOrDefault();
    }

    public async Task<IReadOnlyList<IntakeRecord>> ListForDayAsync(DateTime localDay)
    {
        var all = await ListAsync();
        return all
            .Where(record => record.ReceivedAtUtc.ToLocalTime().Date == localDay.Date)
            .OrderBy(record => record.ReceivedAtUtc)
            .ToList();
    }

    /// <summary>Saves the record; a second receive of the same shipment replaces the first (and deletes its old photo).</summary>
    public async Task SaveAsync(IntakeRecord record)
    {
        await _gate.WaitAsync();
        try
        {
            var all = (await ReadAsync()).ToList();
            var previous = all.FirstOrDefault(r => string.Equals(r.TrackingNumber, record.TrackingNumber, StringComparison.OrdinalIgnoreCase));
            if (previous is not null)
            {
                all.Remove(previous);
                if (previous.HasPhoto && previous.PhotoFile != record.PhotoFile)
                {
                    DeletePhotoFile(previous.PhotoFile!);
                }
            }

            all.Add(record);
            await WriteAsync(all);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Copies a picked or captured photo into the app's own folder and returns its file name and size in bytes.</summary>
    public async Task<(string FileName, long Bytes)> StorePhotoAsync(FileResult photo, string trackingNumber)
    {
        Directory.CreateDirectory(PhotoFolder);
        var fileName = $"{trackingNumber}-{DateTime.UtcNow:yyyyMMddHHmmss}.jpg";
        using var buffer = new MemoryStream();
        await using (var source = await photo.OpenReadAsync())
        {
            await source.CopyToAsync(buffer);
        }

        if (!await TryWriteResizedAsync(buffer, PhotoPath(fileName)))
        {
            buffer.Position = 0;
            await using var target = File.Create(PhotoPath(fileName));
            await buffer.CopyToAsync(target);
        }

        return (fileName, new FileInfo(PhotoPath(fileName)).Length);
    }

    // Phone photos are several megabytes; a label photo is readable at AppConstants.PhotoMaxDimension and a fraction of the size.
    private static async Task<bool> TryWriteResizedAsync(MemoryStream buffer, string path)
    {
        try
        {
            buffer.Position = 0;
            var image = Microsoft.Maui.Graphics.Platform.PlatformImage.FromStream(buffer);
            if (image is null)
            {
                return false;
            }

            using var resized = image.Downsize(AppConstants.PhotoMaxDimension, true);
            await using var target = File.Create(path);
            await resized.SaveAsync(target, Microsoft.Maui.Graphics.ImageFormat.Jpeg, AppConstants.PhotoQuality / 100f);
            return true;
        }
        catch (Exception ex) when (ex is NotSupportedException or PlatformNotSupportedException or InvalidOperationException or IOException)
        {
            return false;
        }
    }

    public void DeletePhotoFile(string photoFile)
    {
        var path = PhotoPath(photoFile);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>Deletes photos (and the photo reference of their records) older than the retention period.</summary>
    public async Task PurgeOldPhotosAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var cutoff = DateTimeOffset.UtcNow.AddDays(-AppConstants.PhotoRetentionDays);
            var all = (await ReadAsync()).ToList();
            var changed = false;
            foreach (var record in all.Where(r => r.HasPhoto && r.ReceivedAtUtc < cutoff))
            {
                DeletePhotoFile(record.PhotoFile!);
                record.PhotoFile = null;
                record.PhotoBytes = 0;
                changed = true;
            }

            if (changed)
            {
                await WriteAsync(all);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<IntakeRecord>> ReadAsync()
    {
        if (!File.Exists(_recordsPath))
        {
            return [];
        }

        try
        {
            await using var stream = File.OpenRead(_recordsPath);
            return await JsonSerializer.DeserializeAsync<List<IntakeRecord>>(stream, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            // A damaged file is treated as empty rather than stopping the app; the photos stay on disk.
            return [];
        }
    }

    private async Task WriteAsync(List<IntakeRecord> records)
    {
        await using var stream = File.Create(_recordsPath);
        await JsonSerializer.SerializeAsync(stream, records, JsonOptions);
    }
}
