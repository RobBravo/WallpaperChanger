using System.IO;
using System.Windows.Media.Imaging;
using WallpaperChanger.Core.Abstractions;

namespace WallpaperChanger.App.Services;

/// <summary>
/// Changes only the monitors whose image is different, and uses the fallback, if there is one, when
/// Windows rejects the per-monitor API.
/// </summary>
public sealed class PerMonitorWallpaperService : IWallpaperService
{
    private readonly IDesktopWallpaperGateway gateway;
    private readonly IWallpaperService? fallback;
    private readonly SemaphoreSlim applyLock = new(1, 1);

    public PerMonitorWallpaperService(IDesktopWallpaperGateway gateway, IWallpaperService? fallback)
    {
        this.gateway = gateway;
        this.fallback = fallback;
    }

    public Task ApplyAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken = default)
    {
        // Windows and the image decoders can take a while, and callers include the UI thread.
        return Task.Run(() => ApplyCoreAsync(imagePathsByMonitorId, cancellationToken), cancellationToken);
    }

    private async Task ApplyCoreAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken)
    {
        await applyLock.WaitAsync(cancellationToken);
        try
        {
            try
            {
                ApplyPerMonitor(imagePathsByMonitorId);
            }
            catch (Exception exception) when (fallback is not null && exception is not UnreadableImageException)
            {
                await fallback.ApplyAsync(imagePathsByMonitorId, cancellationToken);
            }
        }
        finally
        {
            applyLock.Release();
        }
    }

    private void ApplyPerMonitor(IReadOnlyDictionary<string, string> imagePathsByMonitorId)
    {
        var changes = imagePathsByMonitorId
            .Where(pair => !string.Equals(gateway.GetWallpaper(pair.Key), pair.Value, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (var (monitorId, imagePath) in changes)
        {
            EnsureReadable(monitorId, imagePath);
        }

        foreach (var (monitorId, imagePath) in changes)
        {
            gateway.SetWallpaper(monitorId, imagePath);
        }

        gateway.UseFillPosition();
    }

    private static void EnsureReadable(string monitorId, string imagePath)
    {
        try
        {
            using var stream = File.OpenRead(imagePath);
            _ = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;
        }
        catch (Exception exception)
        {
            throw new UnreadableImageException(monitorId, imagePath, exception);
        }
    }
}
