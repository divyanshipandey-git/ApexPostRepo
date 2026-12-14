using Couchbase.Lite;
using ApexPost.Courier.Domain;
using ApexPost.Courier.Offline.Persistence;
using ApexPost.Courier.Offline.Services;

namespace ApexPost.Courier.Offline.Console;

/// <summary>Interactive menu used to try the offline outbox by hand.</summary>
internal sealed class ConsoleHarness(
    CourierDatabase database,
    CouchbaseScanRepository scanRepository,
    OutboxService outboxService)
{
    private int _pendingCount;

    public async Task RunAsync()
    {
        database.AddChangeListener(OnDocumentsChanged);
        _pendingCount = (await scanRepository.GetBySyncStatusAsync(SyncStatus.Pending)).Count;
        PrintBanner();

        var running = true;
        while (running)
        {
            // Refresh the count before drawing the menu so it is correct even if the listener callback has not run yet.
            _pendingCount = (await scanRepository.GetBySyncStatusAsync(SyncStatus.Pending)).Count;
            PrintMenu();
            running = await TryHandleAsync(System.Console.ReadLine()?.Trim());
        }

        database.RemoveChangeListener();
    }

    private void OnDocumentsChanged(IEnumerable<string> changedIds)
    {
        foreach (var id in changedIds)
        {
            WriteColored(ConsoleColor.Cyan, $"\n[Listener] Document changed: {id}");
        }

        _ = Task.Run(async () =>
        {
            var pending = await scanRepository.GetBySyncStatusAsync(SyncStatus.Pending);
            _pendingCount = pending.Count;
        });
    }

    private async Task<bool> TryHandleAsync(string? input)
    {
        try
        {
            return await HandleInputAsync(input);
        }
        catch (Exception ex)
        {
            WriteColored(ConsoleColor.Red, $"Error: {ex.Message}");
            return true;
        }
    }

    private async Task<bool> HandleInputAsync(string? input)
    {
        switch (input)
        {
            case "1": return await AddScanAsync();
            case "2": return await FindByTrackingNumberAsync();
            case "3": return await ListPendingAsync();
            case "4": return await SimulateSyncAsync();
            case "5": return await DeleteScanAsync();
            case "6": return false;
            default:
                System.Console.WriteLine("Invalid option.");
                return true;
        }
    }

    private static void PrintBanner()
    {
        System.Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
        System.Console.WriteLine("║       ApexPost Courier Offline - Console Harness        ║");
        System.Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
        System.Console.WriteLine();
    }

    private void PrintMenu()
    {
        System.Console.WriteLine();
        System.Console.WriteLine($"Pending scans: {_pendingCount}");
        System.Console.WriteLine("────────────────────────────────────────");
        System.Console.WriteLine("1. Add Scan");
        System.Console.WriteLine("2. Find by Tracking Number");
        System.Console.WriteLine("3. List Pending");
        System.Console.WriteLine("4. Simulate Sync");
        System.Console.WriteLine("5. Delete Scan");
        System.Console.WriteLine("6. Exit");
        System.Console.Write("Select option: ");
    }

    /// <summary>Asks a question and returns the trimmed answer, or null (after a message) when it is blank.</summary>
    private static string? AskRequired(string prompt, string missingMessage)
    {
        System.Console.Write(prompt);
        var answer = System.Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(answer))
        {
            System.Console.WriteLine(missingMessage);
            return null;
        }

        return answer;
    }

    private async Task<bool> AddScanAsync()
    {
        System.Console.WriteLine();
        var trackingNumber = AskRequired("Tracking Number: ", "Tracking number required.");
        if (trackingNumber is null) { return true; }

        System.Console.Write("Scan Type (0=Pickup, 1=InTransit, 2=Delivered, 3=Failed): ");
        if (!Enum.TryParse<ScanType>(System.Console.ReadLine(), out var scanType))
        {
            System.Console.WriteLine("Invalid scan type.");
            return true;
        }

        var courierId = AskRequired("Courier ID: ", "Courier ID required.");
        if (courierId is null) { return true; }

        var location = AskRequired("Location: ", "Location required.");
        if (location is null) { return true; }

        System.Console.Write("Notes (optional): ");
        var notes = System.Console.ReadLine()?.Trim();

        var scan = ShipmentScan.Create(trackingNumber, scanType, courierId, location, DateTimeOffset.UtcNow, notes);
        await scanRepository.CreateAsync(scan);
        WriteColored(ConsoleColor.Green, $"Scan created with ID: {scan.Id}");
        return true;
    }

    private async Task<bool> FindByTrackingNumberAsync()
    {
        System.Console.WriteLine();
        var trackingNumber = AskRequired("Tracking Number: ", "Tracking number required.");
        if (trackingNumber is null) { return true; }

        var scans = await scanRepository.GetByTrackingNumberAsync(trackingNumber);
        if (scans.Count == 0)
        {
            System.Console.WriteLine("No scans found for this tracking number.");
            return true;
        }

        System.Console.WriteLine($"\nFound {scans.Count} scan(s):");
        foreach (var scan in scans)
        {
            PrintScan(scan);
        }

        return true;
    }

    private async Task<bool> ListPendingAsync()
    {
        System.Console.WriteLine();
        var scans = await scanRepository.GetBySyncStatusAsync(SyncStatus.Pending);
        _pendingCount = scans.Count;
        if (scans.Count == 0)
        {
            System.Console.WriteLine("No pending scans.");
            return true;
        }

        System.Console.WriteLine($"Pending scans ({scans.Count}):");
        foreach (var scan in scans)
        {
            PrintScan(scan);
        }

        return true;
    }

    private async Task<bool> SimulateSyncAsync()
    {
        System.Console.WriteLine();
        System.Console.WriteLine("Processing pending scans...");
        var processed = await outboxService.ProcessPendingAsync();
        _pendingCount = (await scanRepository.GetBySyncStatusAsync(SyncStatus.Pending)).Count;
        WriteColored(ConsoleColor.Green, $"Sync complete. Processed: {processed}, Remaining pending: {_pendingCount}");
        return true;
    }

    private async Task<bool> DeleteScanAsync()
    {
        System.Console.WriteLine();
        var id = AskRequired("Scan ID to delete: ", "Scan ID required.");
        if (id is null) { return true; }

        await scanRepository.DeleteAsync(id);
        WriteColored(ConsoleColor.Yellow, $"Scan {id} deleted.");
        return true;
    }

    private static void PrintScan(ShipmentScan scan)
    {
        System.Console.WriteLine($"  ID: {scan.Id}");
        System.Console.WriteLine($"  Tracking: {scan.TrackingNumber}");
        System.Console.WriteLine($"  Type: {scan.ScanType}");
        System.Console.WriteLine($"  Courier: {scan.CourierId}");
        System.Console.WriteLine($"  Location: {scan.Location}");
        System.Console.WriteLine($"  Time: {scan.ScannedAtUtc:yyyy-MM-dd HH:mm:ss} UTC");
        System.Console.WriteLine($"  Status: {scan.SyncStatus}");
        if (!string.IsNullOrEmpty(scan.Notes))
        {
            System.Console.WriteLine($"  Notes: {scan.Notes}");
        }

        System.Console.WriteLine();
    }

    private static void WriteColored(ConsoleColor color, string message)
    {
        System.Console.ForegroundColor = color;
        System.Console.WriteLine(message);
        System.Console.ResetColor();
    }
}
