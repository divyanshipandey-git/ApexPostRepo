using System.Threading.Tasks;
using Android.App;
using Android.Content;
using ApexPost.Courier.Droid.Services;
using ApexPost.Courier.Services;

[assembly: Xamarin.Forms.Dependency(typeof(FileShareService))]

namespace ApexPost.Courier.Droid.Services
{
    public class FileShareService : IFileShareService
    {
        public Task ShareTextAsync(string title, string text)
        {
            var intent = new Intent(Intent.ActionSend);
            intent.SetType("text/plain");
            intent.PutExtra(Intent.ExtraSubject, title);
            intent.PutExtra(Intent.ExtraText, text);

            var chooser = Intent.CreateChooser(intent, title);
            chooser.AddFlags(ActivityFlags.NewTask);
            Application.Context.StartActivity(chooser);
            return Task.CompletedTask;
        }
    }
}
