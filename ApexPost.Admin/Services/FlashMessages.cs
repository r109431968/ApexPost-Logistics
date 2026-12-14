namespace ApexPost.Admin.Services;

/// <summary>A short success message ("Shipment created"), shown until the user moves on.</summary>
public sealed class FlashMessage(string text, string css, bool arrived)
{
    public string Text { get; } = text;
    public string Css { get; } = css;

    /// <summary>True once the message is on the page it is meant for; the next navigation removes it.</summary>
    public bool Arrived { get; set; } = arrived;
}

/// <summary>
/// Messages for the current circuit (scoped). The layout's FlashMessageList shows them and calls <see cref="Navigated"/> on every
/// navigation. A message from an action that then navigates (create, save, delete) must survive exactly that navigation and go
/// with the next one; a message about the page the user stays on goes with the next navigation.
/// </summary>
/// <remarks>
/// The first version marked a message as "shown" after its first render - which happened on the page the action was still on -
/// so the navigation that followed removed it at once and "Shipment ... was created" never appeared on the next page. Found by
/// the Playwright screenshot run (b-09, b-10, b-13); <c>FlashMessagesTests</c> keeps it fixed. The rule now depends only on
/// navigations, not on when Blazor happens to render.
/// </remarks>
public sealed class FlashMessages
{
    private readonly List<FlashMessage> _messages = [];

    public event Action? Changed;

    public IReadOnlyList<FlashMessage> Current => _messages;

    /// <summary>For an action that navigates next: the message is shown on the page the action goes to.</summary>
    public void Success(string text) => Add(new FlashMessage(text, "alert-success", arrived: false));

    /// <summary>For an action that stays on this page: the message goes away with the next navigation.</summary>
    public void SuccessHere(string text) => Add(new FlashMessage(text, "alert-success", arrived: true));

    public void Dismiss(FlashMessage message)
    {
        if (_messages.Remove(message))
            Changed?.Invoke();
    }

    /// <summary>Called on every navigation: messages that were already on their page go, the others have now reached theirs.</summary>
    public void Navigated()
    {
        var removed = _messages.RemoveAll(message => message.Arrived);
        foreach (var message in _messages)
            message.Arrived = true;

        if (removed > 0)
            Changed?.Invoke();
    }

    private void Add(FlashMessage message)
    {
        _messages.Add(message);
        Changed?.Invoke();
    }
}
