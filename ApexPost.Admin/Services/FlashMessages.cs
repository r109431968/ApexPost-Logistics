namespace ApexPost.Admin.Services;

/// <summary>A short success message ("Shipment created") shown at the top of the next page, then removed on the next navigation.</summary>
public sealed class FlashMessage(string text, string css)
{
    public string Text { get; } = text;
    public string Css { get; } = css;
    public bool Shown { get; set; }
}

/// <summary>Messages for the current circuit (scoped). The layout's FlashMessageList shows them.</summary>
public sealed class FlashMessages
{
    private readonly List<FlashMessage> _messages = [];

    public event Action? Changed;

    public IReadOnlyList<FlashMessage> Current => _messages;

    public void Success(string text) => Add(new FlashMessage(text, "alert-success"));

    public void Dismiss(FlashMessage message)
    {
        if (_messages.Remove(message))
            Changed?.Invoke();
    }

    /// <summary>Called on navigation: messages that were already on screen go away, new ones stay for the new page.</summary>
    public void RemoveShown()
    {
        if (_messages.RemoveAll(message => message.Shown) > 0)
            Changed?.Invoke();
    }

    private void Add(FlashMessage message)
    {
        _messages.Add(message);
        Changed?.Invoke();
    }
}
