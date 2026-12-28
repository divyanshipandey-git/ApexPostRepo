using ApexPost.Branch.Helpers;
using System.ComponentModel;
using ApexPost.Branch.Controls;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class LabelPage : ContentPage
{
    private readonly BarcodeDrawable _qr = new(BarcodeKind.QrCode);
    private readonly BarcodeDrawable _bar = new(BarcodeKind.Code128);
    private readonly LabelViewModel _viewModel;

    public LabelPage(LabelViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        this.ShareBindingContextWithBehaviors();
        QrView.Drawable = _qr;
        BarView.Drawable = _bar;
        viewModel.PropertyChanged += OnViewModelChanged;
        Redraw();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LabelViewModel.TrackingNumber))
        {
            Redraw();
        }
    }

    // Purely visual: the barcodes are drawn, not bound, so they are redrawn when the tracking number arrives.
    private void Redraw()
    {
        _qr.SetText(_viewModel.TrackingNumber);
        _bar.SetText(_viewModel.TrackingNumber);
        QrView.Invalidate();
        BarView.Invalidate();
    }
}
