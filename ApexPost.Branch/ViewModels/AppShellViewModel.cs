using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The flyout header (who is signed in) and the Sign out item of the flyout footer.</summary>
public sealed class AppShellViewModel : ObservableObject
{
    public AppShellViewModel(AppSession session)
    {
        var user = session.Current;
        UserName = user?.UserName ?? "";
        Role = user?.Role ?? "";
        SignOutCommand = new RelayCommand(() => session.End(SessionEndReason.SignedOut));
    }

    public string UserName { get; }

    public string Role { get; }

    public string SignedInAs => $"{UserName} · {Role}";

    public RelayCommand SignOutCommand { get; }
}
