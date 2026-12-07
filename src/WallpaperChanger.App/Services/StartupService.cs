using Microsoft.Win32;

namespace WallpaperChanger.App.Services;

public interface IRunKeyWriter
{
    void SetValue(string name, string command);

    void DeleteValue(string name);
}

public interface IStartupRegistration
{
    /// <summary>Applies the saved choice when the application starts and returns the resulting state.</summary>
    bool Restore(bool enabled);

    /// <summary>Applies a new choice and returns the resulting state, which Windows may not let the application change.</summary>
    bool SetEnabled(bool enabled);
}

public sealed class StartupService : IStartupRegistration
{
    private const string BackgroundArgument = "--background";
    private readonly IRunKeyWriter runKeyWriter;
    private readonly string applicationName;
    private readonly string executablePath;

    public StartupService(IRunKeyWriter runKeyWriter, string applicationName, string executablePath)
    {
        this.runKeyWriter = runKeyWriter;
        this.applicationName = applicationName;
        this.executablePath = executablePath;
    }

    public static bool IsBackgroundStart(IEnumerable<string> arguments)
    {
        return arguments.Contains(BackgroundArgument, StringComparer.OrdinalIgnoreCase);
    }

    // Registering on every start keeps the path current after the application moves.
    public bool Restore(bool enabled) => SetEnabled(enabled);

    public bool SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            runKeyWriter.DeleteValue(applicationName);
            return false;
        }

        runKeyWriter.SetValue(applicationName, $"\"{executablePath}\" {BackgroundArgument}");
        return true;
    }
}

public sealed class CurrentUserRunKeyWriter : IRunKeyWriter
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public void SetValue(string name, string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        key?.SetValue(name, command, RegistryValueKind.String);
    }

    public void DeleteValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}
