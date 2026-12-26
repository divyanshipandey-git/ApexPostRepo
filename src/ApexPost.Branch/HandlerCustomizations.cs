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
            // WinUI keeps a header row (HeaderContentPresenter) in the ComboBox template even when the header is null, which made a
            // Picker taller than an Entry and pushed the value down. Collapse that row once the template exists.
            handler.PlatformView.Loaded += (sender, _) => CollapseComboBoxHeader((Microsoft.UI.Xaml.Controls.ComboBox)sender);
            CollapseComboBoxHeader(handler.PlatformView);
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
        // 4. Editor (the intake notes box): flat on both platforms, the Border around it draws the frame.
        EditorHandler.Mapper.AppendToMapping("ApexEditorLook", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            handler.PlatformView.Gravity = Android.Views.GravityFlags.Top | Android.Views.GravityFlags.Start;
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });
    }

#if WINDOWS
    private static void CollapseComboBoxHeader(Microsoft.UI.Xaml.Controls.ComboBox comboBox)
    {
        comboBox.ApplyTemplate();
        if (FindByName(comboBox, "HeaderContentPresenter") is Microsoft.UI.Xaml.UIElement header)
        {
            header.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        }
    }

    private static Microsoft.UI.Xaml.DependencyObject? FindByName(Microsoft.UI.Xaml.DependencyObject parent, string name)
    {
        var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is Microsoft.UI.Xaml.FrameworkElement element && element.Name == name)
            {
                return child;
            }

            var found = FindByName(child, name);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
#endif
}
