namespace ApexPost.Branch.WinUI;

/// <summary>Windows entry point: the WinUI application hosts the shared MAUI app.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
