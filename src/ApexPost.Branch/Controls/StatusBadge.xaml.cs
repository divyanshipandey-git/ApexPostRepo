using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

public partial class StatusBadge : ContentView
{
    public static readonly BindableProperty StatusProperty = BindableProperty.Create(
        nameof(Status),
        typeof(ShipmentStatus),
        typeof(StatusBadge),
        ShipmentStatus.Created);

    public StatusBadge()
    {
        InitializeComponent();
    }

    public ShipmentStatus Status
    {
        get => (ShipmentStatus)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }
}
