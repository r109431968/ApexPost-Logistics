using CommunityToolkit.Maui.Core;

namespace ApexPost.Courier.Services;

public sealed partial class ToastService
{
    // On Windows the toolkit shows the toast as an app notification, and Windows decides when its banner appears, so the short
    // duration could remove it before it is seen. Long keeps it for about 3.5 s.
    private static partial ToastDuration GetDuration() => ToastDuration.Long;
}
