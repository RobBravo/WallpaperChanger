using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace WallpaperChanger.App.Services;

/// <summary>Tells the Microsoft Store package apart from the version installed by the setup program.</summary>
public static class PackageIdentity
{
    private const int AppModelErrorNoPackage = 15700;

    public static bool IsPackaged { get; } = HasPackage();

    public static bool IsStartupTaskActivation()
    {
        return IsPackaged && AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask;
    }

    private static bool HasPackage()
    {
        var length = 0;
        return GetCurrentPackageFullName(ref length, null) != AppModelErrorNoPackage;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int length, char[]? fullName);
}
