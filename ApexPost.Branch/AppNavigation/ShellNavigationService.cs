using ApexPost.Branch.Services;

namespace ApexPost.Branch.AppNavigation;

/// <summary>
/// <see cref="INavigationService"/> over Shell: every navigation is Shell.Current.GoToAsync with a route URI.
/// Week 8 pushed pages with constructor parameters; Week 9 passes only a route and its query parameters.
/// </summary>
public sealed class ShellNavigationService : INavigationService
{
    public Task GoToAsync(string route) => RunOnShellAsync(shell => shell.GoToAsync(route));

    public Task GoToAsync(string route, ShellNavigationQueryParameters parameters) =>
        RunOnShellAsync(shell => shell.GoToAsync(route, parameters));

    public Task GoBackAsync(ShellNavigationQueryParameters? result = null) =>
        RunOnShellAsync(shell => result is null ? shell.GoToAsync(Routes.Back) : shell.GoToAsync(Routes.Back, result));

    public async Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        var page = CurrentPage();
        return page is not null && await MainThread.InvokeOnMainThreadAsync(() => page.DisplayAlertAsync(title, message, accept, cancel));
    }

    public async Task AlertAsync(string title, string message, string cancel = "OK")
    {
        if (CurrentPage() is { } page)
            await MainThread.InvokeOnMainThreadAsync(() => page.DisplayAlertAsync(title, message, cancel));
    }

    private static Page? CurrentPage() =>
        Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;

    private static async Task RunOnShellAsync(Func<Shell, Task> navigate)
    {
        if (Shell.Current is not { } shell)
            return;
        try
        {
            await MainThread.InvokeOnMainThreadAsync(() => navigate(shell));
        }
        catch (Exception exception)
        {
            // A wrong route is a bug: log it rather than crash the app from a button.
            ErrorLog.Write("Navigation", exception);
        }
    }
}
