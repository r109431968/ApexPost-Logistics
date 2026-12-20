using System.Windows.Input;

namespace ApexPost.Branch.Mvvm;

/// <summary>
/// Our own asynchronous ICommand for API calls (sign-in, load, refresh, save, delete).
/// * It can't run twice at once: while a call is running, CanExecute is false, so the bound Button is disabled and a double
///   tap cannot create two shipments. Execute also checks again, in case two taps arrive before the UI updates.
/// * Errors are not thrown out of the command: the ViewModel's code catches them and shows a message (see ViewModelBase).
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private bool _isRunning;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            _isRunning = value;
            RaiseCanExecuteChanged();
        }
    }

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

    // ICommand.Execute returns void, so this is the one place where async void is right: it awaits the real work.
    // ViewModels turn API errors into messages themselves; this catch is only the last safety net, so that a bug
    // can never crash the app from a button.
    public async void Execute(object? parameter)
    {
        try
        {
            await ExecuteAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"Unhandled error in a command: {exception}");
        }
    }

    public async Task ExecuteAsync()
    {
        if (!CanExecute(null))
            return;

        IsRunning = true;
        try
        {
            await _execute();
        }
        finally
        {
            IsRunning = false;
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>The same with a typed parameter, for example the tapped shipment of a list (SelectionChangedCommand).</summary>
public sealed class AsyncRelayCommand<T> : ICommand
{
    private readonly Func<T?, Task> _execute;
    private readonly Func<T?, bool>? _canExecute;
    private bool _isRunning;

    public AsyncRelayCommand(Func<T?, Task> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool IsRunning => _isRunning;

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke(Cast(parameter)) ?? true);

    public async void Execute(object? parameter)
    {
        try
        {
            await ExecuteAsync(Cast(parameter));
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"Unhandled error in a command: {exception}");
        }
    }

    public async Task ExecuteAsync(T? parameter)
    {
        if (_isRunning || !(_canExecute?.Invoke(parameter) ?? true))
            return;

        _isRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter);
        }
        finally
        {
            _isRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private static T? Cast(object? parameter) => parameter is T value ? value : default;
}
