using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace WallpaperChanger.App.Tests;

internal static class ImageEncoderWarmUp
{
    // System.Drawing intermittently finds no encoder when parallel test classes save their first image at the
    // same time. The application saves from a single serialized place, so only the tests need this.
    [ModuleInitializer]
    internal static void Initialize()
    {
        using var bitmap = new Bitmap(1, 1);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
    }
}
