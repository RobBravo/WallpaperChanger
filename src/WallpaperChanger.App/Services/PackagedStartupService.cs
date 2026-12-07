using Windows.ApplicationModel;

namespace WallpaperChanger.App.Services;

public interface IPackagedStartupTask
{
    StartupTaskState State { get; }

    void RequestEnable();

    void Disable();
}

/// <summary>
/// Uses the startup task of the package. Windows owns its state, which the user can also change in Settings, so the
/// saved choice never overrides it.
/// </summary>
public sealed class PackagedStartupService : IStartupRegistration
{
    private readonly IPackagedStartupTask startupTask;

    public PackagedStartupService(IPackagedStartupTask startupTask)
    {
        this.startupTask = startupTask;
    }

    public bool Restore(bool enabled) => IsEnabled();

    public bool SetEnabled(bool enabled)
    {
        if (enabled)
        {
            startupTask.RequestEnable();
        }
        else
        {
            startupTask.Disable();
        }

        return IsEnabled();
    }

    private bool IsEnabled() => startupTask.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
}

public sealed class WindowsStartupTask : IPackagedStartupTask
{
    // Must match the TaskId in the package manifest.
    private const string TaskId = "WallpaperChangerStartup";

    public StartupTaskState State => Run(async () => (await StartupTask.GetAsync(TaskId)).State);

    public void RequestEnable() => Run(async () => await (await StartupTask.GetAsync(TaskId)).RequestEnableAsync());

    public void Disable() => Run(async () =>
    {
        (await StartupTask.GetAsync(TaskId)).Disable();
        return true;
    });

    // These calls are short, and running them on the thread pool keeps the UI thread from waiting on itself.
    private static T Run<T>(Func<Task<T>> action) => Task.Run(action).GetAwaiter().GetResult();
}
