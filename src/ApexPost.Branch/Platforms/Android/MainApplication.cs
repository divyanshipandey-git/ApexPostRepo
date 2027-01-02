using Android.App;
using Android.Runtime;

namespace ApexPost.Branch;

[Application]
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
        : base(handle, ownership)
    {
    }

    // Couchbase Lite needs to know the Android context before the database is opened (it is created while the app starts).
    public override void OnCreate()
    {
        Couchbase.Lite.Support.Droid.Activate(this);
        base.OnCreate();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
