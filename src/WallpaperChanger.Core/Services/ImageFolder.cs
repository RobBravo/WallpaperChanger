namespace WallpaperChanger.Core.Services;

public static class ImageFolder
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".bmp", ".webp" };

    /// <summary>Returns the images in a folder, or null when the folder is missing or cannot be read.</summary>
    public static string[]? GetImages(string? folderPath, bool includeSubfolders, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return null;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            // Bounds folders that link back to one of their parents.
            MaxRecursionDepth = 8,
            IgnoreInaccessible = true
        };

        try
        {
            var images = new List<string>();
            foreach (var path in Directory.EnumerateFiles(folderPath, "*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Extensions.Contains(Path.GetExtension(path)))
                {
                    images.Add(path);
                }
            }

            return images.ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
