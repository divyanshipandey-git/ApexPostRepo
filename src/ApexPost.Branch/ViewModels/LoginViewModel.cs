using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Services;
using ApexPost.Branch.Validation;

namespace ApexPost.Branch.ViewModels;

/// <summary>The sign-in screen: two text boxes and one command. The API decides whether the credentials are right.</summary>
public sealed partial class LoginViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string _email = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string _password = string.Empty;

    public LoginViewModel(IShipmentDataService data, string? initialMessage = null)
    {
        _data = data;
        ErrorMessage = initialMessage;
    }

    public string ApiAddress => Services.ApiAddress.Display;

    // The form rule lives in LoginValidator; the API stays the judge of the credentials.
    private bool CanSignIn() => LoginValidator.IsComplete(Email, Password) && !IsBusy;

    protected override void OnBusyChanged() => SignInCommand.NotifyCanExecuteChanged();

    [RelayCommand(CanExecute = nameof(CanSignIn), AllowConcurrentExecutions = false)]
    private async Task SignInAsync()
    {
        await RunAsync(async () =>
        {
            await _data.SignInAsync(Email, Password);
            Password = string.Empty;
            Navigator.ShowShell();
        });
    }
}
