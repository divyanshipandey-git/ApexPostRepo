using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The binding context of the Shell: the signed-in user in the flyout header and the Sign out menu item.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IShipmentDataService _data;

    public ShellViewModel(IShipmentDataService data, SessionState session)
    {
        _data = data;
        Session = session;
    }

    public SessionState Session { get; }

    [RelayCommand]
    private void SignOut()
    {
        _data.SignOut();
        Navigator.ShowSignIn();
    }
}
