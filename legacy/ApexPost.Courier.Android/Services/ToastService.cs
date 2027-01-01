using Android.App;
using Android.Widget;
using ApexPost.Courier.Droid.Services;
using ApexPost.Courier.Services;

[assembly: Xamarin.Forms.Dependency(typeof(ToastService))]

namespace ApexPost.Courier.Droid.Services
{
    public class ToastService : IToastService
    {
        public void Show(string message)
        {
            Toast.MakeText(Application.Context, message, ToastLength.Short).Show();
        }
    }
}
