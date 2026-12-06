namespace WallpaperChanger.Core.Abstractions;

/// <summary>The image assigned to a monitor is missing, corrupt, or in an unsupported format.</summary>
public sealed class UnreadableImageException : Exception
{
    public UnreadableImageException(string monitorId, string imagePath, Exception? innerException = null)
        : base($"The image could not be read: {imagePath}", innerException)
    {
        MonitorId = monitorId;
        ImagePath = imagePath;
    }

    public string MonitorId { get; }

    public string ImagePath { get; }
}
