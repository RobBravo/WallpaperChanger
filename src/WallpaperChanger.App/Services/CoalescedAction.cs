namespace WallpaperChanger.App.Services;

/// <summary>
/// Runs an action once for a burst of requests, never in parallel, and once more when a request arrives while it runs.
/// </summary>
public sealed class CoalescedAction
{
    private readonly Func<Task> action;
    private readonly TimeSpan delay;
    private readonly Action<Exception> onError;
    private readonly object stateLock = new();
    private bool isPending;
    private bool isRunning;

    public CoalescedAction(Func<Task> action, TimeSpan delay, Action<Exception> onError)
    {
        this.action = action;
        this.delay = delay;
        this.onError = onError;
    }

    public void Request()
    {
        lock (stateLock)
        {
            isPending = true;
            if (isRunning)
            {
                return;
            }

            isRunning = true;
        }

        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        while (true)
        {
            await Task.Delay(delay);
            lock (stateLock)
            {
                isPending = false;
            }

            try
            {
                await action();
            }
            catch (Exception exception)
            {
                onError(exception);
            }

            lock (stateLock)
            {
                if (!isPending)
                {
                    isRunning = false;
                    return;
                }
            }
        }
    }
}
