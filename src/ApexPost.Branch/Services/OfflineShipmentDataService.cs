using ApexPost.Branch.Data;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Sync;

namespace ApexPost.Branch.Services;

/// <summary>
/// The data service the screens use. It wraps the live API service and adds the offline behaviour, so ViewModels do not change:
/// reads go to the API when it can be reached and are copied into Couchbase (masked, see <see cref="ShipmentCacheRules"/>),
/// and are answered from Couchbase when the server cannot be reached. Creating a shipment and changing a status are saved on the
/// device first and queued in the outbox; the <see cref="OutboxService"/> sends them when it can.
/// Editing the details and deleting a shipment need the server and fail with the usual "can't reach the server" message offline.
/// </summary>
public sealed class OfflineShipmentDataService(
    IShipmentDataService live,
    ShipmentCacheRepository cache,
    OutboxRepository outbox,
    MetaRepository meta,
    CouchbaseDatabase database,
    ShipmentVersionStore versions,
    OutboxService sync,
    ConnectivityMonitor network,
    TimeProvider clock) : IShipmentDataService, IShipmentCache
{
    // ------------------------------------------------------------------------------------------------ session

    public Task<SessionInfo> SignInAsync(string email, string password, CancellationToken cancellationToken = default) =>
        live.SignInAsync(email, password, cancellationToken);

    public void SignOut() => live.SignOut();

    // ------------------------------------------------------------------------------------------------ cache reads

    public DateTimeOffset? LastUpdatedUtc => meta.GetDate(MetaRepository.ShipmentsRefreshed);

    public ShipmentPage? GetCachedPage(ShipmentQuery query)
    {
        var rows = cache.All(query.Status);
        return rows.Count == 0 ? null : FromCache(rows, query);
    }

    public Shipment? GetCachedShipment(string trackingNumber) =>
        cache.Get(trackingNumber) is { } cached ? ApplyWaitingStatus(cached.Shipment) : null;

    // ------------------------------------------------------------------------------------------------ reads

    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        if (network.IsOnline)
        {
            try
            {
                return await live.GetDashboardAsync(cancellationToken);
            }
            catch (ApiProblemException ex) when (ex.Kind == ApiErrorKind.Network)
            {
                // fall through to the copy on the device
            }
        }

        return ShipmentCacheRules.Dashboard(cache.All(), new DateTimeOffset(DateTime.Today).ToUniversalTime());
    }

    public async Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        if (network.IsOnline)
        {
            try
            {
                var page = await live.GetShipmentsAsync(query, cancellationToken);
                var now = clock.GetUtcNow();
                cache.Upsert(page.Items, at: now);
                meta.SetDate(MetaRepository.ShipmentsRefreshed, now);
                return new ShipmentPage
                {
                    Items = page.Items.Select(ApplyWaitingStatus).ToList(),
                    Page = page.Page,
                    PageSize = page.PageSize,
                    TotalCount = page.TotalCount,
                    TotalPages = page.TotalPages,
                    LastUpdatedUtc = now,
                };
            }
            catch (ApiProblemException ex) when (ex.Kind == ApiErrorKind.Network)
            {
                // fall through to the copy on the device
            }
        }

        return FromCache(cache.All(query.Status), query);
    }

    public async Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        if (network.IsOnline)
        {
            try
            {
                var shipment = await live.GetShipmentAsync(trackingNumber, cancellationToken);
                cache.Upsert([shipment], versions.Take(trackingNumber), clock.GetUtcNow());
                return ApplyWaitingStatus(shipment);
            }
            catch (ApiProblemException ex) when (ex.Kind == ApiErrorKind.Network)
            {
                // fall through to the copy on the device
            }
        }

        return GetCachedShipment(trackingNumber)
            ?? throw new ApiProblemException(ApiErrorKind.Network, 0, userMessage: "This shipment is not saved on the phone and there is no connection.");
    }

    public async Task<IReadOnlyList<ScanEvent>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        if (network.IsOnline)
        {
            try
            {
                return await live.GetScansAsync(trackingNumber, cancellationToken);
            }
            catch (ApiProblemException ex) when (ex.Kind == ApiErrorKind.Network)
            {
                // scan history is not kept on the device
            }
        }

        return [];
    }

    // ------------------------------------------------------------------------------------------------ writes

    public async Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var local = OutboxEntryFactory.LocalShipment(draft, now);
        database.InTransaction(() =>
        {
            cache.Upsert([local], at: now);
            outbox.Save(OutboxEntryFactory.ForNewShipment(draft, now));
        });

        await SendIfPossibleAsync();
        return local;
    }

    public async Task UpdateStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var version = cache.Get(trackingNumber)?.Version;
        database.InTransaction(() =>
        {
            outbox.Save(OutboxEntryFactory.ForStatus(trackingNumber, status, version, now));
            cache.SetStatus(trackingNumber, status);
        });

        await SendIfPossibleAsync();
    }

    public Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default) =>
        live.UpdateShipmentAsync(trackingNumber, draft, cancellationToken);

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await live.DeleteShipmentAsync(trackingNumber, cancellationToken);
        cache.Remove(trackingNumber);
    }

    // ------------------------------------------------------------------------------------------------ helpers

    private async Task SendIfPossibleAsync()
    {
        if (network.IsOnline)
        {
            // Sent before the screen reloads, so the list shows what the server has. Offline it stays queued.
            await sync.SendNowAsync();
        }
    }

    private ShipmentPage FromCache(IReadOnlyList<CachedShipment> rows, ShipmentQuery query)
    {
        var page = ShipmentCacheRules.Page(rows.Select(r => r with { Shipment = ApplyWaitingStatus(r.Shipment) }), query);
        return new ShipmentPage
        {
            Items = page.Items,
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
            TotalPages = page.TotalPages,
            IsFromCache = true,
            LastUpdatedUtc = LastUpdatedUtc,
        };
    }

    /// <summary>A status change that is saved on the device but not sent yet shows at once, even where the server still has the old one.</summary>
    private Shipment ApplyWaitingStatus(Shipment shipment)
    {
        var waiting = outbox.PendingOldestFirst()
            .LastOrDefault(e => e.Operation == OutboxOperation.UpdateStatus
                                && string.Equals(e.TrackingNumber, shipment.TrackingNumber, StringComparison.OrdinalIgnoreCase));
        return waiting is not null && Enum.TryParse<ShipmentStatus>(waiting.RequestedStatus, out var status)
            ? shipment.WithStatus(status)
            : shipment;
    }
}
