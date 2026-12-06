using WallpaperChanger.App.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class CoalescedActionTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task A_burst_of_requests_runs_once()
    {
        var runs = 0;
        var action = new CoalescedAction(() => Task.FromResult(Interlocked.Increment(ref runs)), Delay, _ => { });

        action.Request();
        action.Request();
        action.Request();

        Assert.True(await WpfTestHost.WaitUntilAsync(() => Volatile.Read(ref runs) > 0));
        await Task.Delay(250);
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task A_request_made_while_running_runs_again_afterwards_and_never_in_parallel()
    {
        var runs = 0;
        var active = 0;
        var overlapped = false;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var action = new CoalescedAction(
            async () =>
            {
                overlapped |= Interlocked.Increment(ref active) > 1;
                Interlocked.Increment(ref runs);
                started.TrySetResult();
                await release.Task;
                Interlocked.Decrement(ref active);
            },
            Delay,
            _ => { });

        action.Request();
        await started.Task;
        action.Request();
        await Task.Delay(150);
        Assert.Equal(1, runs);
        release.SetResult();

        Assert.True(await WpfTestHost.WaitUntilAsync(() => Volatile.Read(ref runs) == 2), "The second request was lost.");
        Assert.False(overlapped);
    }

    [Fact]
    public async Task A_failure_is_reported_and_does_not_block_later_requests()
    {
        var runs = 0;
        var errors = new List<string>();
        var action = new CoalescedAction(
            () => Interlocked.Increment(ref runs) == 1 ? throw new InvalidOperationException("boom") : Task.CompletedTask,
            Delay,
            exception => errors.Add(exception.Message));

        action.Request();
        Assert.True(await WpfTestHost.WaitUntilAsync(() => errors.Count == 1));
        await Task.Delay(50);
        action.Request();

        Assert.True(await WpfTestHost.WaitUntilAsync(() => Volatile.Read(ref runs) == 2));
        Assert.Equal(new[] { "boom" }, errors);
    }
}
