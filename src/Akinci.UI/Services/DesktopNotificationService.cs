using Akinci.Application.Ports;
using Akinci.UI.ViewModels;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Threading;
using AppNotificationType = Akinci.Application.Ports.NotificationType;
using AvaNotificationType = Avalonia.Controls.Notifications.NotificationType;

namespace Akinci.UI.Services;

/// <summary>
/// Avalonia WindowNotificationManager kullanarak pencerenin sol altında kısa bildirimler gösteren servis.
/// </summary>
public sealed class DesktopNotificationService : INotificationService
{
    private WindowNotificationManager? _notificationManager;

    public void AttachWindow(TopLevel topLevel)
    {
        _notificationManager = new WindowNotificationManager(topLevel)
        {
            Position = NotificationPosition.BottomLeft,
            MaxItems = 3,
            Margin = new Avalonia.Thickness(0, 0, 0, 48) // Alt çubuğu örtmesin
        };
    }

    public void ShowNotification(string title, string message, AppNotificationType type = AppNotificationType.Information) =>
        Show(new ToastViewModel(title, message), type);

    public void ShowNotification(string title, string message, AppNotificationType type, string actionLabel, Action action) =>
        Show(new ToastViewModel(title, message, actionLabel, action), type);

    private void Show(ToastViewModel toast, AppNotificationType type)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_notificationManager is not { } manager) return;

            var avaloniaType = type switch
            {
                AppNotificationType.Success => AvaNotificationType.Success,
                AppNotificationType.Warning => AvaNotificationType.Warning,
                AppNotificationType.Error => AvaNotificationType.Error,
                _ => AvaNotificationType.Information
            };

            // Düğmesi olan ya da sorun bildiren bildirim okunacak kadar kalsın
            bool important = toast.HasAction || type is AppNotificationType.Warning or AppNotificationType.Error;
            toast.CloseRequested += () => manager.Close(toast);
            manager.Show(toast, avaloniaType, TimeSpan.FromSeconds(important ? 7 : 3.5));
        });
    }
}
