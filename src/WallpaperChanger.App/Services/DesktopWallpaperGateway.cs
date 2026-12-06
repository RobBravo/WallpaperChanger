using System.Runtime.InteropServices;

namespace WallpaperChanger.App.Services;

public interface IDesktopWallpaperGateway
{
    string? GetWallpaper(string monitorId);

    void SetWallpaper(string monitorId, string imagePath);

    void UseFillPosition();
}

/// <summary>Sets the wallpaper of each monitor through the Windows IDesktopWallpaper API.</summary>
public sealed class DesktopWallpaperGateway : IDesktopWallpaperGateway
{
    private static readonly Guid ClassId = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");

    public string? GetWallpaper(string monitorId) => Use(api =>
    {
        api.GetWallpaper(monitorId, out var path);
        return path;
    });

    public void SetWallpaper(string monitorId, string imagePath) => Use(api =>
    {
        api.SetWallpaper(monitorId, imagePath);
        return true;
    });

    public void UseFillPosition() => Use(api =>
    {
        api.GetPosition(out var position);
        if (position != WallpaperPosition.Fill)
        {
            api.SetPosition(WallpaperPosition.Fill);
        }

        return true;
    });

    private static T Use<T>(Func<IDesktopWallpaper, T> action)
    {
        var instance = Activator.CreateInstance(Type.GetTypeFromCLSID(ClassId, throwOnError: true)!)!;
        try
        {
            return action((IDesktopWallpaper)instance);
        }
        finally
        {
            Marshal.FinalReleaseComObject(instance);
        }
    }

    private enum WallpaperPosition
    {
        Center = 0,
        Tile = 1,
        Stretch = 2,
        Fit = 3,
        Fill = 4,
        Span = 5
    }

    // The order of the members is the COM vtable order and must not change.
    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper(
            [MarshalAs(UnmanagedType.LPWStr)] string? monitorId,
            [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

        void GetWallpaper(
            [MarshalAs(UnmanagedType.LPWStr)] string? monitorId,
            [MarshalAs(UnmanagedType.LPWStr)] out string? wallpaper);

        void GetMonitorDevicePathAt(uint monitorIndex, [MarshalAs(UnmanagedType.LPWStr)] out string monitorId);

        void GetMonitorDevicePathCount(out uint count);

        void GetMonitorRect([MarshalAs(UnmanagedType.LPWStr)] string monitorId, out NativeRectangle rectangle);

        void SetBackgroundColor(uint color);

        void GetBackgroundColor(out uint color);

        void SetPosition(WallpaperPosition position);

        void GetPosition(out WallpaperPosition position);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
