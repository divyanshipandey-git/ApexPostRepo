using Microsoft.Maui.Handlers;

namespace ApexPost.Branch;

/// <summary>
/// Handler customisations. Every MAUI control (Entry, Picker, Button) is created by a handler that owns a native view
/// (Android EditText / Spinner-like EditText / MaterialButton, WinUI TextBox / ComboBox / Button).
/// <c>Mapper.AppendToMapping</c> adds code that runs after MAUI has applied its own property mapping, so the native view
/// can be adjusted where the cross-platform API has no property for it. The platform code sits behind #if.
/// </summary>
public static class HandlerCustomizations
{
    public static void Register()
    {
        // 1. Entry: no underline on Android, no border box on Windows (the Border around it draws the frame).
        EntryHandler.Mapper.AppendToMapping("ApexEntryLook", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

        // 2. Picker: the same flat look, so a Picker and an Entry sit in the same kind of frame.
        PickerHandler.Mapper.AppendToMapping("ApexPickerLook", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            // WinUI shows the Title as a header above the value; show it as the placeholder instead, so a Picker looks like an Entry.
            handler.PlatformView.Header = null;
            handler.PlatformView.PlaceholderText = view.Title;
#endif
        });

        // 3. Button: flat on Android (no raised shadow or press animation), normal-case text on both.
        ButtonHandler.Mapper.AppendToMapping("ApexButtonFeel", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.StateListAnimator = null;
            handler.PlatformView.SetAllCaps(false);
#elif WINDOWS
            handler.PlatformView.UseSystemFocusVisuals = false;
#endif
        });
    }
}
