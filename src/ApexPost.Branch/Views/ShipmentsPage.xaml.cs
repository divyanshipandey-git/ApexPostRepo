using ApexPost.Branch.Helpers;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ShipmentsPage : ContentPage
{
    public ShipmentsPage(ShipmentListViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        this.ShareBindingContextWithBehaviors();
    }
}
