using ApexPost.Branch.Helpers;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class NotificationsPage : ContentPage
{
    public NotificationsPage(NotificationsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        this.ShareBindingContextWithBehaviors();
    }
}
