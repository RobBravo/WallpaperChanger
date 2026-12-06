using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WallpaperChanger.App.ViewModels;

namespace WallpaperChanger.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon notifyIcon;
    private readonly Stream iconStream;

    public TrayIconService(MainViewModel viewModel, Action openWindow, Func<Task> exitApplication)
    {
        var iconResource = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Assets/WallpaperChanger.ico", UriKind.Absolute));
        iconStream = iconResource?.Stream
            ?? throw new InvalidOperationException("Could not load the application icon.");

        var menu = TrayMenu.Create(viewModel, openWindow, exitApplication);

        notifyIcon = new NotifyIcon
        {
            Icon = new Icon(iconStream),
            Text = "WallpaperChanger",
            Visible = true,
            ContextMenuStrip = menu
        };

        notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                openWindow();
            }
        };
    }

    public void Dispose()
    {
        notifyIcon.Visible = false;
        notifyIcon.ContextMenuStrip?.Dispose();
        notifyIcon.Dispose();
        iconStream.Dispose();
    }
}
