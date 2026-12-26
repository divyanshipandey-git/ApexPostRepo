using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ScannerPage : ContentPage
{
    public ScannerPage(ScannerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    // The camera must start every time the page is shown and stop every time it is left, so the page lifecycle drives the ViewModel.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        (BindingContext as ScannerViewModel)?.StartCommand.Execute(null);
    }

    protected override void OnDisappearing()
    {
        (BindingContext as ScannerViewModel)?.StopCommand.Execute(null);
        base.OnDisappearing();
    }
}
