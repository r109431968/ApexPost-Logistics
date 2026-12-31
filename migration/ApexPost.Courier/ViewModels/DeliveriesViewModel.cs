using System.Collections.ObjectModel;
using ApexPost.Courier.Models;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// Today's deliveries. What changed from the Xamarin version:
/// <list type="bullet">
/// <item>Services come through the constructor (they were looked up with the Xamarin service locator).</item>
/// <item>BaseViewModel and Command were replaced by CommunityToolkit.Mvvm (ObservableObject, [ObservableProperty], [RelayCommand]).</item>
/// <item>The Acr.UserDialogs loading box became the RefreshView spinner (<see cref="IsRefreshing"/>).</item>
/// <item>The Xamarin timer → an IDispatcher timer; the Xamarin main-thread helper → MainThread (only where a call can come from
/// another thread: connectivity events). After an await the code is already back on the UI thread.</item>
/// <item>The Xamarin message subscription → WeakReferenceMessenger (<see cref="IRecipient{T}"/>), unregistered in <see cref="Deactivate"/>.</item>
/// <item>The Connectivity handler is removed when the page disappears (the legacy app never removed it).</item>
/// </list>
/// </summary>
public sealed partial class DeliveriesViewModel : ObservableObject, IRecipient<DeliveryCompletedMessage>
{
    private readonly IDeliveryStore _store;
    private readonly INavigationService _navigation;
    private readonly IConnectivity _connectivity;
    private readonly IMessenger _messenger;
    private IDispatcherTimer? _clock;

    public DeliveriesViewModel(
        IDeliveryStore store,
        IDeviceInfoService deviceInfo,
        INavigationService navigation,
        IConnectivity connectivity,
        IMessenger messenger)
    {
        _store = store;
        _navigation = navigation;
        _connectivity = connectivity;
        _messenger = messenger;

        DeviceDescription = deviceInfo.GetDeviceDescription();
        UpdateConnectionText();

        // Registered for as long as the list page exists: the message arrives while the details page is on top.
        _messenger.Register(this);
    }

    public ObservableCollection<Delivery> Deliveries { get; } = [];

    public string DeviceDescription { get; }

    public string RemainingText => $"{Deliveries.Count(d => !d.IsDelivered)} of {Deliveries.Count} still to deliver";

    [ObservableProperty]
    public partial string ClockText { get; set; } = "";

    [ObservableProperty]
    public partial string ConnectionText { get; set; } = "";

    /// <summary>Bound to RefreshView.IsRefreshing: true while the list loads (from pull to refresh or from the first appearance).</summary>
    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    public partial string? LoadError { get; set; }

    /// <summary>Loads (or reloads) today's deliveries. AsyncRelayCommand blocks a second run while one is going on.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsRefreshing = true;
        LoadError = null;
        try
        {
            var items = await _store.LoadTodayAsync();

            Deliveries.Clear();
            foreach (var item in items)
                Deliveries.Add(item);
            OnPropertyChanged(nameof(RemainingText));
        }
        catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException)
        {
            LoadError = "Today's deliveries could not be read.";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private Task OpenDeliveryAsync(Delivery? delivery) =>
        delivery is null ? Task.CompletedTask : _navigation.GoToDeliveryAsync(delivery.TrackingNumber);

    /// <summary>A delivery was marked as delivered on the details page: replace its row so the badge and the count update.</summary>
    public void Receive(DeliveryCompletedMessage message)
    {
        var updated = _store.Find(message.TrackingNumber);
        if (updated is null)
            return;

        for (var i = 0; i < Deliveries.Count; i++)
        {
            if (Deliveries[i].TrackingNumber != message.TrackingNumber)
                continue;

            Deliveries[i] = updated;
            break;
        }

        OnPropertyChanged(nameof(RemainingText));
    }

    /// <summary>Starts the header clock on the page's dispatcher (was the Xamarin timer with a running flag).</summary>
    public void StartClock(IDispatcher dispatcher)
    {
        if (_clock is not null)
            return;

        _clock = dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(1);
        _clock.Tick += OnClockTick;
        UpdateClock();
        _clock.Start();
    }

    public void StopClock()
    {
        if (_clock is null)
            return;

        _clock.Stop();
        _clock.Tick -= OnClockTick;
        _clock = null;
    }

    public void StartWatchingConnection()
    {
        _connectivity.ConnectivityChanged += OnConnectivityChanged;
        UpdateConnectionText();
    }

    public void StopWatchingConnection() => _connectivity.ConnectivityChanged -= OnConnectivityChanged;

    /// <summary>Called when the list page is removed for good: stop receiving messages.</summary>
    public void Deactivate() => _messenger.UnregisterAll(this);

    private void OnClockTick(object? sender, EventArgs e) => UpdateClock();

    private void UpdateClock() => ClockText = DateTime.Now.ToString("HH:mm:ss");

    // Connectivity events can arrive on a background thread.
    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e) =>
        MainThread.BeginInvokeOnMainThread(UpdateConnectionText);

    private void UpdateConnectionText() =>
        ConnectionText = _connectivity.NetworkAccess == NetworkAccess.Internet ? "Online" : "Offline";
}
