using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// What every screen's ViewModel shares: IsBusy while an API call runs, an error message for the user, and one place that
/// turns API errors into messages (<see cref="RunAsync"/>). A 401 anywhere ends the session: <see cref="AppSession"/> clears
/// the token and the app goes back to the sign-in page with "Session expired".
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
    private bool _isBusy;
    private string? _errorMessage;
    private bool _canRetry;

    protected ViewModelBase(AppSession session)
    {
        Session = session;
    }

    protected AppSession Session { get; }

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

    public bool IsNotBusy => !IsBusy;

    /// <summary>The message shown in the error banner, or null.</summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        protected set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>True after "Can't reach the server": the banner then shows a "Try again" button.</summary>
    public bool CanRetry
    {
        get => _canRetry;
        protected set => SetProperty(ref _canRetry, value);
    }

    /// <summary>Lets a ViewModel re-check its commands' CanExecute when IsBusy changes.</summary>
    protected virtual void OnBusyChanged()
    {
    }

    /// <summary>
    /// Runs one API call: sets IsBusy, clears the old message and turns every error into a message for the user, so the app
    /// never crashes on an API error. <paramref name="handle"/> may take an error first (for example to put validation
    /// messages next to the fields) and returns true when it did. Returns true when the call succeeded.
    /// </summary>
    protected async Task<bool> RunAsync(Func<Task> action, Func<DataServiceException, bool>? handle = null)
    {
        IsBusy = true;
        ErrorMessage = null;
        CanRetry = false;
        try
        {
            await action();
            return true;
        }
        catch (DataServiceException error)
        {
            if (handle?.Invoke(error) == true)
                return false;

            if (error.Kind == DataErrorKind.Unauthorized)
            {
                // The token is no longer accepted: clear it and go back to the sign-in page ("Session expired").
                Session.End(SessionEndReason.Expired);
                return false;
            }

            ErrorMessage = error.UserMessage;
            CanRetry = error.Kind == DataErrorKind.Network;
            return false;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            ErrorLog.Write(GetType().Name, error);
            ErrorMessage = "Something went wrong. Please try again.";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
