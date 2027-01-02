using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

public partial class DeliveriesPage : ContentPage
{
    private readonly DeliveriesViewModel _viewModel;

    // Shell creates the page through the service provider, which supplies the view model.
    public DeliveriesPage(DeliveriesViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.Start();
        await _viewModel.LoadAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.Stop();
        base.OnDisappearing();
    }
}
