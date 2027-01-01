using CommunityToolkit.Maui.Alerts;

namespace ApexPost.Courier.Services;

/// <summary>A short message at the bottom of the screen, from the CommunityToolkit.Maui toast (works on Android and Windows).</summary>
public sealed class ToastService : IToastService
{
    public Task ShowAsync(string message) => Toast.Make(message).Show();
}
