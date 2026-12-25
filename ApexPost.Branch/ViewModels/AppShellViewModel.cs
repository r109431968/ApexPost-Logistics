using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>Flyout header (signed-in user) and footer (Sign out).</summary>
public sealed partial class AppShellViewModel : ObservableObject
{
    private readonly AppSession _session;

    public AppShellViewModel(AppSession session)
    {
        _session = session;
        SignedInAs = session.Current is { } user ? $"{user.UserName} · {user.Role}" : "";
    }

    public string SignedInAs { get; }

    [RelayCommand]
    private void SignOut() => _session.End(SessionEndReason.SignedOut);
}
