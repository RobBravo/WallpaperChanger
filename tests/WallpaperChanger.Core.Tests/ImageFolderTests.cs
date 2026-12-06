using WallpaperChanger.Core.Services;
using Xunit;

namespace WallpaperChanger.Core.Tests;

public sealed class ImageFolderTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public ImageFolderTests()
    {
        Directory.CreateDirectory(root);
    }

    [Fact]
    public void Finds_every_supported_format_and_ignores_other_files()
    {
        foreach (var name in new[] { "a.jpg", "b.JPEG", "c.png", "d.bmp", "e.webp", "notes.txt", "webp" })
        {
            Create(name);
        }

        Assert.Equal(new[] { "a.jpg", "b.JPEG", "c.png", "d.bmp", "e.webp" }, Names(ImageFolder.GetImages(root, includeSubfolders: false)));
    }

    [Theory]
    [InlineData(false, new[] { "top.jpg" })]
    [InlineData(true, new[] { "deep.webp", "inner.png", "top.jpg" })]
    public void Reads_subfolders_only_when_asked(bool includeSubfolders, string[] expected)
    {
        Create("top.jpg");
        Create("one/inner.png");
        Create("one/two/deep.webp");

        Assert.Equal(expected, Names(ImageFolder.GetImages(root, includeSubfolders)));
    }

    [Fact]
    public void Distinguishes_a_missing_folder_from_an_empty_one()
    {
        Assert.Null(ImageFolder.GetImages(null, includeSubfolders: true));
        Assert.Null(ImageFolder.GetImages(" ", includeSubfolders: true));
        Assert.Null(ImageFolder.GetImages(Path.Combine(root, "missing"), includeSubfolders: true));
        Assert.Empty(ImageFolder.GetImages(root, includeSubfolders: true)!);
    }

    [Fact]
    public void Stops_when_cancelled()
    {
        Create("a.txt");

        Assert.Throws<OperationCanceledException>(() => ImageFolder.GetImages(root, includeSubfolders: true, new CancellationToken(canceled: true)));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private void Create(string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
    }

    private static IEnumerable<string?> Names(string[]? paths) => paths!.Select(Path.GetFileName).Order(StringComparer.Ordinal);
}
