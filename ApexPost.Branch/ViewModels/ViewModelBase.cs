using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// What every screen's ViewModel shares: busy state, the error banner, and the 401 rule (session expired → sign-in page).
/// Week 9: built on CommunityToolkit.Mvvm. [ObservableProperty] generates the property and its PropertyChanged event,
/// [NotifyPropertyChangedFor] also refreshes the computed property that depends on it. The hand-written ObservableObject,
/// RelayCommand and AsyncRelayCommand of Weeks 7–8 were removed (they stay in Git history).
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    protected ViewModelBase(AppSession session)
    {
        Session = session;
    }

    protected AppSession Session { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    public partial bool IsBusy { get; private set; }

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; protected set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>True after a network failure: the error banner shows "Try again".</summary>
    [ObservableProperty]
    public partial bool CanRetry { get; protected set; }

    /// <summary>What the error banner's "Try again" runs (each screen points it at its load or save command).</summary>
    public virtual IAsyncRelayCommand? RetryCommand => null;

    /// <summary>Lets a ViewModel re-check the CanExecute of its commands when IsBusy changes.</summary>
    protected virtual void OnBusyChanged()
    {
    }

    partial void OnIsBusyChanged(bool value) => OnBusyChanged();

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
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception error)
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

    /// <summary>Shows a message in the error banner (for device-side problems that are not API errors).</summary>
    protected void ShowError(string message, bool canRetry = false)
    {
        ErrorMessage = message;
        CanRetry = canRetry;
    }

    protected void ClearError()
    {
        ErrorMessage = null;
        CanRetry = false;
    }
}
