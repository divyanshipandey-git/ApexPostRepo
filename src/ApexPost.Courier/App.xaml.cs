namespace ApexPost.Courier;

public partial class App : Application
{
    private readonly AppShell _shell;

    public App(AppShell shell)
    {
        InitializeComponent();
        _shell = shell;
    }

    // Replaces the legacy `MainPage = new NavigationPage(...)`.
    protected override Window CreateWindow(IActivationState? activationState) => new(_shell);
}
