using System.Runtime.InteropServices;

namespace WallpaperChanger.App.Services;

/// <summary>Detects an instance that is already running in this Windows session and asks it to show its window.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle activationEvent;
    private RegisteredWaitHandle? registration;

    public SingleInstance(string name)
    {
        // The event exists for as long as an instance holds it, so its creator is the primary instance.
        activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}", out var createdNew);
        IsPrimary = createdNew;
    }

    public bool IsPrimary { get; }

    /// <summary>The callback runs on a thread-pool thread.</summary>
    public void OnActivationRequested(Action callback)
    {
        registration = ThreadPool.RegisterWaitForSingleObject(
            activationEvent,
            (_, _) => callback(),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void RequestActivation()
    {
        // Windows lets only the process the user just started hand over the foreground.
        AllowSetForegroundWindow(-1);
        activationEvent.Set();
    }

    public void Dispose()
    {
        registration?.Unregister(null);
        activationEvent.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
