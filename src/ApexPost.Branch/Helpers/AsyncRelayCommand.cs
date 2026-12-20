using System.Windows.Input;

namespace ApexPost.Branch.Helpers;

/// <summary>
/// Own ICommand for async work (sign-in, load, refresh, save, delete).
/// While the task runs <see cref="IsRunning"/> is true and <see cref="CanExecute"/> returns false, so a double tap can
/// never start the same call twice (for example create two shipments). An exception is handed to the error handler
/// instead of escaping from an async void method, so the app does not crash.
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;
    private readonly Action<Exception>? _onError;
    private bool _isRunning;

    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null, Action<Exception>? onError = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
        _onError = onError;
    }

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
        : this(_ => (execute ?? throw new ArgumentNullException(nameof(execute)))(), canExecute is null ? null : _ => canExecute(), onError)
    {
    }

    public event EventHandler? CanExecuteChanged;

    public bool IsRunning => _isRunning;

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke(parameter) ?? true);

    // ICommand.Execute returns void, so the async work is started here and awaited inside ExecuteAsync.
    public async void Execute(object? parameter) => await ExecuteAsync(parameter);

    public async Task ExecuteAsync(object? parameter = null)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter);
        }
        catch (Exception ex)
        {
            if (_onError is null)
            {
                System.Diagnostics.Debug.WriteLine($"Unhandled command error: {ex}");
            }
            else
            {
                _onError(ex);
            }
        }
        finally
        {
            _isRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>Tells every bound control to ask <see cref="CanExecute"/> again.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
