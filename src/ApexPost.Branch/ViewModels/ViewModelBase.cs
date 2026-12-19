using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// State every screen shares: IsBusy while a call runs, an error message, and a Retry for network failures.
/// <see cref="RunAsync"/> wraps a call so API errors become messages and never crash the app.
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
    private bool _isBusy;
    private string? _errorMessage;
    private bool _canRetry;
    private Func<Task>? _lastOperation;

    protected ViewModelBase()
    {
        RetryCommand = new AsyncRelayCommand(RetryAsync, () => _lastOperation is not null);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
                OnBusyChanged();
            }
        }
    }

    public bool IsNotBusy => !_isBusy;

    public string? ErrorMessage
    {
        get => _errorMessage;
        protected set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorMessage);

    /// <summary>True after a network failure: the screen offers a Retry button.</summary>
    public bool CanRetry
    {
        get => _canRetry;
        private set => SetProperty(ref _canRetry, value);
    }

    public AsyncRelayCommand RetryCommand { get; }

    /// <summary>Runs one API operation with IsBusy on, and turns any failure into <see cref="ErrorMessage"/>.</summary>
    protected async Task RunAsync(Func<Task> operation)
    {
        _lastOperation = operation;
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

    protected virtual void HandleProblem(ApiProblemException problem)
    {
        ErrorMessage = problem.UserMessage;
        CanRetry = problem.Kind == ApiErrorKind.Network;
    }

    /// <summary>Lets a ViewModel re-evaluate its commands when IsBusy changes.</summary>
    protected virtual void OnBusyChanged()
    {
    }

    protected void ClearError()
    {
        ErrorMessage = null;
        CanRetry = false;
    }

    private Task RetryAsync() => _lastOperation is null ? Task.CompletedTask : RunAsync(_lastOperation);
}
