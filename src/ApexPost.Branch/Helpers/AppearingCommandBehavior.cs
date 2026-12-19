using System.Windows.Input;

namespace ApexPost.Branch.Helpers;

/// <summary>
/// Runs a command every time its page appears (for example "load the list"), so pages need no Appearing event handler in
/// code-behind. Used in XAML: <c>&lt;helpers:AppearingCommandBehavior Command="{Binding LoadCommand}" /&gt;</c>.
/// </summary>
public sealed class AppearingCommandBehavior : Behavior<Page>
{
    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(AppearingCommandBehavior), null);

    private Page? _page;

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttachedTo(Page page)
    {
        base.OnAttachedTo(page);
        _page = page;
        BindingContext = page.BindingContext;
        page.BindingContextChanged += OnPageBindingContextChanged;
        page.Appearing += OnPageAppearing;
    }

    protected override void OnDetachingFrom(Page page)
    {
        page.BindingContextChanged -= OnPageBindingContextChanged;
        page.Appearing -= OnPageAppearing;
        _page = null;
        base.OnDetachingFrom(page);
    }

    private void OnPageBindingContextChanged(object? sender, EventArgs e) => BindingContext = _page?.BindingContext;

    private void OnPageAppearing(object? sender, EventArgs e)
    {
        var command = Command;
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }
}
