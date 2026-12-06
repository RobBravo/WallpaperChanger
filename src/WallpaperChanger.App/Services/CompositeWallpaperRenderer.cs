using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Models;

namespace WallpaperChanger.App.Services;

public sealed class CompositeWallpaperRenderer
{
    public Bitmap Render(
        IReadOnlyList<MonitorDescriptor> monitors,
        IReadOnlyDictionary<string, string> imagePathsByMonitorId)
    {
        var left = monitors.Min(monitor => monitor.Left);
        var top = monitors.Min(monitor => monitor.Top);
        var right = monitors.Max(monitor => monitor.Left + monitor.Width);
        var bottom = monitors.Max(monitor => monitor.Top + monitor.Height);

        var bitmap = new Bitmap(right - left, bottom - top, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Black);

        foreach (var monitor in monitors)
        {
            if (!imagePathsByMonitorId.TryGetValue(monitor.Id, out var imagePath))
            {
                continue;
            }

            try
            {
                DrawCover(graphics, imagePath, new Rectangle(monitor.Left - left, monitor.Top - top, monitor.Width, monitor.Height));
            }
            catch (Exception exception) when (exception
                is IOException
                or UnauthorizedAccessException
                or ArgumentException
                or ExternalException
                or OutOfMemoryException) // GDI+ reports corrupt and unsupported files as out of memory.
            {
                bitmap.Dispose();
                throw new UnreadableImageException(monitor.Id, imagePath, exception);
            }
        }

        return bitmap;
    }

    private static void DrawCover(Graphics graphics, string imagePath, Rectangle target)
    {
        using var image = Image.FromFile(imagePath);
        var scale = Math.Max((float)target.Width / image.Width, (float)target.Height / image.Height);
        var sourceWidth = target.Width / scale;
        var sourceHeight = target.Height / scale;
        var sourceX = (image.Width - sourceWidth) / 2;
        var sourceY = (image.Height - sourceHeight) / 2;

        graphics.DrawImage(image, target, sourceX, sourceY, sourceWidth, sourceHeight, GraphicsUnit.Pixel);
    }
}
