using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Binding context of AppShell: the flyout header shows the signed-in user, and the flyout has a Sign out item.</summary>
public sealed class ShellViewModel : ObservableObject
{
    private readonly IShipmentDataService _data;

    public ShellViewModel(IShipmentDataService data, SessionState session)
    {
        _data = data;
        Session = session;
        SignOutCommand = new RelayCommand(() =>
        {
            _data.SignOut();
            Navigator.ShowSignIn();
        });
    }

    public SessionState Session { get; }

    public RelayCommand SignOutCommand { get; }
}
