using ApexPost.Branch.Helpers;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class OutboxPage : ContentPage
{
    public OutboxPage(OutboxViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        this.ShareBindingContextWithBehaviors();
    }
}
