using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using WpfImage = System.Windows.Controls.Image;

namespace WallpaperChanger.App.Views;

/// <summary>
/// Loads a reduced preview into an Image off the UI thread, and releases it while the Image is not visible
/// so that the application does not hold bitmaps while it runs in the tray.
/// </summary>
public static class PreviewImage
{
    public const int MaxDecodePixels = 800;

    public static readonly DependencyProperty PathProperty = DependencyProperty.RegisterAttached(
        "Path",
        typeof(string),
        typeof(PreviewImage),
        new PropertyMetadata(null, OnPathChanged));

    private static readonly DependencyProperty VersionProperty = DependencyProperty.RegisterAttached(
        "Version",
        typeof(int),
        typeof(PreviewImage),
        new PropertyMetadata(0));

    public static string? GetPath(DependencyObject target) => (string?)target.GetValue(PathProperty);

    public static void SetPath(DependencyObject target, string? value) => target.SetValue(PathProperty, value);

    private static void OnPathChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not WpfImage image)
        {
            return;
        }

        image.IsVisibleChanged -= OnIsVisibleChanged;
        image.IsVisibleChanged += OnIsVisibleChanged;
        Update(image);
    }

    private static void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Update((WpfImage)sender);
    }

    private static void Update(WpfImage image)
    {
        var version = (int)image.GetValue(VersionProperty) + 1;
        image.SetValue(VersionProperty, version);

        var path = GetPath(image);
        if (!image.IsVisible || string.IsNullOrWhiteSpace(path))
        {
            image.Source = null;
            return;
        }

        _ = LoadAsync(image, path, version);
    }

    private static async Task LoadAsync(WpfImage image, string path, int version)
    {
        BitmapSource? preview;
        try
        {
            preview = await Task.Run(() => Load(path)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Decoders fail in many ways; the view shows its fallback text whenever there is no source.
            preview = null;
        }

        await image.Dispatcher.InvokeAsync(() =>
        {
            if ((int)image.GetValue(VersionProperty) == version)
            {
                image.Source = preview;
            }
        });
    }

    private static BitmapSource Load(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var width = frame.PixelWidth;
        var height = frame.PixelHeight;
        stream.Position = 0;

        var preview = new BitmapImage();
        preview.BeginInit();
        preview.CacheOption = BitmapCacheOption.OnLoad;
        preview.StreamSource = stream;
        if (width >= height && width > MaxDecodePixels)
        {
            preview.DecodePixelWidth = MaxDecodePixels;
        }
        else if (height > MaxDecodePixels)
        {
            preview.DecodePixelHeight = MaxDecodePixels;
        }

        preview.EndInit();
        preview.Freeze();
        return preview;
    }
}
