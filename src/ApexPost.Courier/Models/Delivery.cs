using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Courier.Models;

public partial class Delivery : ObservableObject
{
    public int Id { get; set; }

    public string TrackingNumber { get; set; } = string.Empty;

    public string Recipient { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string Window { get; set; } = string.Empty;

    public int Parcels { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(StatusColor))]
    private bool _delivered;

    [JsonIgnore]
    public string StatusText => Delivered ? "Delivered" : "On the way";

    [JsonIgnore]
    public Color StatusColor => Delivered ? Color.FromArgb("#2E7D32") : Color.FromArgb("#E65100");
}
