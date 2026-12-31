using CommunityToolkit.Maui.Core;

namespace ApexPost.Courier.Services;

public sealed partial class ToastService
{
    // Android shows a native toast. Short (about 2 s) matches the legacy ToastLength.Short.
    private static partial ToastDuration GetDuration() => ToastDuration.Short;
}
