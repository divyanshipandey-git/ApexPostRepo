using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using Microsoft.Maui.Graphics;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The in-app banner: a card drawn over the top of whatever page is open. It shows one notification for
/// <see cref="ShowSeconds"/> seconds and then hides itself; a tap on it opens the shipment (or the Notifications page).
/// Touches outside the card go through to the page below.
/// </summary>
public sealed class BannerOverlay : WindowOverlay
{
    public const int ShowSeconds = 4;

    private readonly BannerElement _banner = new();
    private readonly NotificationOpener _opener;
    private CancellationTokenSource? _hideTimer;

    public BannerOverlay(IWindow window, NotificationOpener opener)
        : base(window)
    {
        _opener = opener;
        EnableDrawableTouchHandling = true;
        AddWindowElement(_banner);
        Tapped += OnTapped;
    }

    /// <summary>Shows the notification at the top, replacing the one that is showing. Safe to call from any thread.</summary>
    public void Show(AppNotification notification) => MainThread.BeginInvokeOnMainThread(() =>
    {
        _banner.Current = notification;
        Invalidate();

        _hideTimer?.Cancel();
        _hideTimer = new CancellationTokenSource();
        var token = _hideTimer.Token;
        _ = Task.Delay(TimeSpan.FromSeconds(ShowSeconds), token).ContinueWith(
            _ => MainThread.BeginInvokeOnMainThread(Hide),
            token,
            TaskContinuationOptions.OnlyOnRanToCompletion,
            TaskScheduler.Default);
    });

    private void Hide()
    {
        _banner.Current = null;
        Invalidate();
    }

    private void OnTapped(object? sender, WindowOverlayTappedEventArgs e)
    {
        if (_banner.Current is not { } notification || !e.WindowOverlayElements.Contains(_banner))
        {
            return;
        }

        _hideTimer?.Cancel();
        Hide();
        _ = _opener.OpenAsync(notification);
    }

    private sealed class BannerElement : IWindowOverlayElement
    {
        private RectF _bounds = RectF.Zero;

        public AppNotification? Current { get; set; }

        public bool Contains(Point point) => Current is not null && _bounds.Contains((float)point.X, (float)point.Y);

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (Current is not { } notification)
            {
                _bounds = RectF.Zero;
                return;
            }

            var top = DeviceInfo.Platform == DevicePlatform.Android ? 40f : 12f;
            _bounds = new RectF(12, top, Math.Max(0, dirtyRect.Width - 24), 72);

            canvas.SaveState();
            canvas.FillColor = Color.FromArgb("#1E3A8A");
            canvas.FillRoundedRectangle(_bounds, 14);
            canvas.StrokeColor = Color.FromArgb("#F59E0B");
            canvas.StrokeSize = 2;
            canvas.DrawRoundedRectangle(_bounds, 14);

            canvas.FontColor = Colors.White;
            canvas.FontSize = 15;
            canvas.Font = new Microsoft.Maui.Graphics.Font("OpenSansSemibold");
            canvas.DrawString(notification.Title, _bounds.X + 14, _bounds.Y + 8, _bounds.Width - 28, 24, HorizontalAlignment.Left, VerticalAlignment.Top);

            canvas.FontColor = Color.FromArgb("#DBEAFE");
            canvas.FontSize = 13;
            canvas.Font = new Microsoft.Maui.Graphics.Font("OpenSansRegular");
            canvas.DrawString(notification.Body, _bounds.X + 14, _bounds.Y + 32, _bounds.Width - 28, 34, HorizontalAlignment.Left, VerticalAlignment.Top, TextFlow.ClipBounds);
            canvas.RestoreState();
        }
    }
}
