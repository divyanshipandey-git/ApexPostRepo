using CommunityToolkit.Mvvm.Messaging.Messages;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Messages;

/// <summary>What the dispatch bag answers when the scanner page reports one scanned tracking number.</summary>
public sealed record BagScanResult(BagEntry Entry, int Count, int Limit);

/// <summary>
/// Sent by the scanner page (scanner?purpose=bag) for every tracking number it reads. The dispatch bag page answers it,
/// so the scanner can show the result at once while it keeps scanning. The two pages never hold a reference to each other.
/// </summary>
public sealed class BagScanRequest : AsyncRequestMessage<BagScanResult>
{
    public BagScanRequest(string trackingNumber) => TrackingNumber = trackingNumber;

    public string TrackingNumber { get; }
}
