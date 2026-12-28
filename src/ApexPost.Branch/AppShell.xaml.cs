using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class AppShell : Shell
{
    public AppShell(ShellViewModel viewModel)
    {
        InitializeComponent();
        Helpers.ThemeManager.UpdateShellIconColor(Helpers.ThemeManager.IsDark, this);
        BindingContext = viewModel;
    }
}
