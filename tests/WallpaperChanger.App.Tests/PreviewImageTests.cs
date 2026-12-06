using System.Windows;
using System.Windows.Media.Imaging;
using WallpaperChanger.App.Views;
using Xunit;
using WpfImage = System.Windows.Controls.Image;

namespace WallpaperChanger.App.Tests;

public sealed class PreviewImageTests : IDisposable
{
    private readonly string temporaryDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public PreviewImageTests()
    {
        Directory.CreateDirectory(temporaryDirectory);
    }

    [Theory]
    [InlineData(3200, 1600, 800, 400)]
    [InlineData(1600, 3200, 400, 800)]
    [InlineData(300, 200, 300, 200)]
    public void Preview_is_decoded_no_larger_than_the_limit_and_never_enlarged(int width, int height, int expectedWidth, int expectedHeight)
    {
        var path = CreateImage("image.png", width, height);

        WpfTestHost.Run(async () =>
        {
            var image = new WpfImage();
            var window = ShowOffscreen(image);

            PreviewImage.SetPath(image, path);

            Assert.True(await WpfTestHost.WaitUntilAsync(() => image.Source is not null), "The preview was not loaded.");
            var bitmap = Assert.IsAssignableFrom<BitmapSource>(image.Source);
            Assert.Equal(expectedWidth, bitmap.PixelWidth);
            Assert.Equal(expectedHeight, bitmap.PixelHeight);
            window.Close();
        });
    }

    [Fact]
    public void Preview_is_released_while_hidden_and_restored_when_shown_again()
    {
        var path = CreateImage("image.png", 100, 100);

        WpfTestHost.Run(async () =>
        {
            var image = new WpfImage();
            var window = ShowOffscreen(image);
            PreviewImage.SetPath(image, path);
            Assert.True(await WpfTestHost.WaitUntilAsync(() => image.Source is not null), "The preview was not loaded.");

            window.Hide();
            Assert.Null(image.Source);

            window.Show();
            Assert.True(await WpfTestHost.WaitUntilAsync(() => image.Source is not null), "The preview was not restored.");
            window.Close();
        });
    }

    [Fact]
    public void Unreadable_image_clears_the_previous_preview()
    {
        var path = CreateImage("image.png", 100, 100);
        var corruptPath = Path.Combine(temporaryDirectory, "corrupt.jpg");
        File.WriteAllText(corruptPath, "not an image");

        WpfTestHost.Run(async () =>
        {
            var image = new WpfImage();
            var window = ShowOffscreen(image);
            PreviewImage.SetPath(image, path);
            Assert.True(await WpfTestHost.WaitUntilAsync(() => image.Source is not null), "The preview was not loaded.");

            PreviewImage.SetPath(image, corruptPath);
            await Task.Delay(300);

            Assert.Null(image.Source);
            window.Close();
        });
    }

    [Fact]
    public void Preview_loads_when_the_caller_has_no_synchronization_context()
    {
        var path = CreateImage("image.png", 100, 100);

        WpfTestHost.Run(async () =>
        {
            var image = new WpfImage();
            var window = ShowOffscreen(image);
            var context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            PreviewImage.SetPath(image, path);
            SynchronizationContext.SetSynchronizationContext(context);

            Assert.True(await WpfTestHost.WaitUntilAsync(() => image.Source is not null), "The preview was not loaded.");
            window.Close();
        });
    }

    public void Dispose()
    {
        Directory.Delete(temporaryDirectory, recursive: true);
    }

    private static Window ShowOffscreen(UIElement content)
    {
        var window = new Window
        {
            Content = content,
            Width = 200,
            Height = 200,
            Left = -20000,
            Top = -20000,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false,
            ShowInTaskbar = false
        };
        window.Show();
        return window;
    }

    private string CreateImage(string fileName, int width, int height)
    {
        var path = Path.Combine(temporaryDirectory, fileName);
        using var bitmap = new System.Drawing.Bitmap(width, height);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
    }
}
