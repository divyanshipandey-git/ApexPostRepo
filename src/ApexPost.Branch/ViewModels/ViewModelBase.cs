using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// State every screen shares: IsBusy while a call runs, an error message, and a Retry for network failures.
/// <see cref="RunAsync"/> wraps an API call: it sets IsBusy, clears the old error, and turns any exception into a message.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    private Func<Task>? _lastOperation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _canRetry;

    public bool IsNotBusy => !IsBusy;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    protected async Task RunAsync(Func<Task> operation)
    {
        _lastOperation = operation;
        RetryCommand.NotifyCanExecuteChanged();
        ErrorMessage = null;
        CanRetry = false;
        IsBusy = true;
        try
        {
            await operation();
        }
        catch (Exception ex)
        {
            HandleProblem(ApiErrorMapper.From(ex));
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Turns an API problem into the text on screen; a ViewModel overrides it to react to a particular kind of problem.</summary>
    protected virtual void HandleProblem(ApiProblemException problem)
    {
        ErrorMessage = problem.UserMessage;
        CanRetry = problem.Kind == ApiErrorKind.Network;
    }

    /// <summary>Called when IsBusy changes, so a ViewModel can refresh the commands that depend on it.</summary>
    protected virtual void OnBusyChanged()
    {
    }

    protected void ClearError()
    {
        ErrorMessage = null;
        CanRetry = false;
    }

    partial void OnIsBusyChanged(bool value) => OnBusyChanged();

    private bool HasLastOperation() => _lastOperation is not null;

    [RelayCommand(CanExecute = nameof(HasLastOperation))]
    private Task RetryAsync() => _lastOperation is null ? Task.CompletedTask : RunAsync(_lastOperation);
}
