using Android.App;
using Android.Runtime;

namespace ApexPost.Branch;

// Debug builds use network_security_config.xml, which allows plain HTTP to 10.0.2.2 (the emulator's address for the PC) and
// nothing else, so the emulator can reach the API in Development. Release builds keep Android's default: HTTPS only.
#if DEBUG
[Application(NetworkSecurityConfig = "@xml/network_security_config")]
#else
[Application]
#endif
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
        : base(handle, ownership)
    {
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
