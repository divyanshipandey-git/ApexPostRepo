using System.Text.Json;
using ApexPost.Branch.Data;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Sync;

namespace ApexPost.Branch.Services;

/// <summary>
/// Keeps the counter intake records (Couchbase, collection "intakes") and their photos (files in the "intake-photos" folder next to
/// the database) on the device. Saving an intake also adds an outbox entry in the same transaction, so the record and the
/// request to send it are saved together or not at all. The photo never leaves the device.
/// Photos older than <see cref="AppConstants.PhotoRetentionDays"/> days are deleted when the app starts.
/// An intake file from before Week 10 (JSON) is moved into the database the first time the store is used.
/// </summary>
public sealed class IntakeStore(CouchbaseDatabase database, IntakeRepository intakes, OutboxRepository outbox, OutboxService sync, TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _recordsPath = Path.Combine(FileSystem.AppDataDirectory, "intake-records.json");
    private bool _migrated;

    public string PhotoFolder { get; } = Path.Combine(FileSystem.AppDataDirectory, "intake-photos");

    public string PhotoPath(string photoFile) => Path.Combine(PhotoFolder, photoFile);

    public async Task<IReadOnlyList<IntakeRecord>> ListAsync()
    {
        await MigrateOldFileAsync();
        return intakes.All();
    }

    /// <summary>The newest record for a shipment, or null if it was never received on this device.</summary>
    public async Task<IntakeRecord?> GetAsync(string trackingNumber)
    {
        await MigrateOldFileAsync();
        return intakes.Get(trackingNumber);
    }

    public async Task<IReadOnlyList<IntakeRecord>> ListForDayAsync(DateTime localDay)
    {
        var all = await ListAsync();
        return all
            .Where(record => record.ReceivedAtUtc.ToLocalTime().Date == localDay.Date)
            .OrderBy(record => record.ReceivedAtUtc)
            .ToList();
    }

    /// <summary>Saves the record and queues it for the server; a second receive of the same shipment replaces the first (and deletes its old photo).</summary>
    public async Task SaveAsync(IntakeRecord record)
    {
        await MigrateOldFileAsync();
        var previous = intakes.Get(record.TrackingNumber);

        database.InTransaction(() =>
        {
            intakes.Save(record);
            outbox.Save(OutboxEntryFactory.ForIntake(record, clock.GetUtcNow()));
        });

        if (previous is { HasPhoto: true } && previous.PhotoFile != record.PhotoFile)
        {
            DeletePhotoFile(previous.PhotoFile!);
        }

        sync.Kick();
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
    public Task PurgeOldPhotosAsync()
    {
        var cutoff = clock.GetUtcNow().AddDays(-AppConstants.PhotoRetentionDays);
        foreach (var record in intakes.All().Where(r => r.HasPhoto && r.ReceivedAtUtc < cutoff))
        {
            DeletePhotoFile(record.PhotoFile!);
            record.PhotoFile = null;
            record.PhotoBytes = 0;
            intakes.Save(record);
        }

        return Task.CompletedTask;
    }

    /// <summary>One-time move of the Week 9 JSON file into the database. The old records are not sent: they were never queued.</summary>
    private async Task MigrateOldFileAsync()
    {
        if (_migrated)
        {
            return;
        }

        _migrated = true;
        if (!File.Exists(_recordsPath))
        {
            return;
        }

        try
        {
            await using var stream = File.OpenRead(_recordsPath);
            var old = await JsonSerializer.DeserializeAsync<List<IntakeRecord>>(stream, JsonOptions) ?? [];
            foreach (var record in old)
            {
                intakes.Save(record);
            }
        }
        catch (JsonException)
        {
            // A damaged file is treated as empty rather than stopping the app; the photos stay on disk.
        }

        File.Delete(_recordsPath);
    }
}
