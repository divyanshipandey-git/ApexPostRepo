using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;
using ApexPost.Branch.Validation;

namespace ApexPost.Branch.ViewModels;

/// <summary>Sign-in screen: e-mail and password, a button that is enabled only when both are filled, and a message for failures.</summary>
public sealed class LoginViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private string _email = string.Empty;
    private string _password = string.Empty;

    /// <param name="data">The data service (sign-in goes through it).</param>
    /// <param name="initialMessage">For example "Session expired. Please sign in again." after a 401.</param>
    public LoginViewModel(IShipmentDataService data, string? initialMessage = null)
    {
        _data = data;
        ErrorMessage = initialMessage;
        SignInCommand = new AsyncRelayCommand(SignInAsync, CanSignIn);
    }

    public string Email
    {
        get => _email;
        set
        {
            if (SetProperty(ref _email, value))
            {
                SignInCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
            {
                SignInCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Shown under the form so staff can see which server the app talks to.</summary>
    public string ApiAddress => Services.ApiAddress.Display;

    public AsyncRelayCommand SignInCommand { get; }

    // The form rule lives in LoginValidator; the API stays the judge of the credentials.
    private bool CanSignIn() => LoginValidator.IsComplete(Email, Password) && !IsBusy;

    protected override void OnBusyChanged() => SignInCommand.RaiseCanExecuteChanged();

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
