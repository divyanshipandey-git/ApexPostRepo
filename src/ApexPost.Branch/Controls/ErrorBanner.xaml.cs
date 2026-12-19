using System.Windows.Input;

namespace ApexPost.Branch.Controls;

/// <summary>The red message box every screen uses for API and network errors.</summary>
public partial class ErrorBanner : ContentView
{
    public static readonly BindableProperty MessageProperty =
        BindableProperty.Create(nameof(Message), typeof(string), typeof(ErrorBanner), string.Empty);

    public static readonly BindableProperty ShowRetryProperty =
        BindableProperty.Create(nameof(ShowRetry), typeof(bool), typeof(ErrorBanner), false);

    public static readonly BindableProperty RetryCommandProperty =
        BindableProperty.Create(nameof(RetryCommand), typeof(ICommand), typeof(ErrorBanner), null);

    public ErrorBanner()
    {
        InitializeComponent();
    }

    public string? Message
    {
        get => (string?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public bool ShowRetry
    {
        get => (bool)GetValue(ShowRetryProperty);
        set => SetValue(ShowRetryProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => (ICommand?)GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }
}
