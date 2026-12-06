namespace WallpaperChanger.Core.Abstractions;

/// <summary>The image assigned to a monitor is missing, corrupt, or in an unsupported format.</summary>
public sealed class UnreadableImageException : Exception
{
    public UnreadableImageException(string monitorId, string imagePath, Exception? innerException = null)
        : base($"No se pudo leer la imagen: {imagePath}", innerException)
    {
        MonitorId = monitorId;
        ImagePath = imagePath;
    }

    public string MonitorId { get; }

    public string ImagePath { get; }
}
