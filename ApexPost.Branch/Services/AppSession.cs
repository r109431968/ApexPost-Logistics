using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Why a session ended: the user signed out, or the API answered 401.</summary>
public enum SessionEndReason
{
    SignedOut,
    Expired
}

/// <summary>
/// Holds the signed-in user and the JWT in memory for one session. Created once in <see cref="App"/>. When the session ends,
/// <see cref="Ended"/> tells the app to put the sign-in page back as the window root.
/// </summary>
public sealed class AppSession
{
    public UserSession? Current { get; private set; }

    /// <summary>Why the last session ended; the sign-in page shows "Session expired" when it was a 401.</summary>
    public SessionEndReason? LastEndReason { get; private set; }

    public bool IsSignedIn => Current is not null;

    public event EventHandler? Started;

    public event EventHandler<SessionEndReason>? Ended;

    public void Start(UserSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Current = session;
        LastEndReason = null;
        Started?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Clears the token. Safe to call twice: only the first call raises <see cref="Ended"/>.</summary>
    public void End(SessionEndReason reason)
    {
        if (Current is null)
            return;

        Current = null;
        LastEndReason = reason;
        Ended?.Invoke(this, reason);
    }
}
