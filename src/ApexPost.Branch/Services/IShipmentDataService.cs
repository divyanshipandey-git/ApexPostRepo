using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Everything the screens need from the back end. Two implementations return the same shapes:
/// <see cref="InMemoryShipmentDataService"/> (Week 7, sample data) and <see cref="ApiShipmentDataService"/> (Week 8, the live
/// ApexPost API). Only ViewModels call this; pages never do. Every failure is an <see cref="ApiProblemException"/>.
/// </summary>
public interface IShipmentDataService
{
    /// <summary>Signs in with an ApexPost account and starts the session (the token stays in memory).</summary>
    Task<SessionInfo> SignInAsync(string email, string password, CancellationToken cancellationToken = default);

    /// <summary>Ends the session (clears the in-memory token).</summary>
    void SignOut();

    Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken = default);

    Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default);

    Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScanEvent>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default);

    Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default);

    Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default);

    /// <summary>The API's status endpoint (courier role only; other roles get 403).</summary>
    Task UpdateStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default);

    Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default);
}
