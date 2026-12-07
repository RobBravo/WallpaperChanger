using WallpaperChanger.App.Services;
using Windows.ApplicationModel;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class PackagedStartupServiceTests
{
    [Theory]
    [InlineData(StartupTaskState.Enabled, true)]
    [InlineData(StartupTaskState.EnabledByPolicy, true)]
    [InlineData(StartupTaskState.Disabled, false)]
    [InlineData(StartupTaskState.DisabledByUser, false)]
    [InlineData(StartupTaskState.DisabledByPolicy, false)]
    public void Restoring_reports_the_state_in_windows_without_changing_it(StartupTaskState state, bool expected)
    {
        var task = new FakeStartupTask(state);

        Assert.Equal(expected, new PackagedStartupService(task).Restore(!expected));

        Assert.Equal(state, task.State);
    }

    [Theory]
    [InlineData(StartupTaskState.Disabled, true, true)]
    [InlineData(StartupTaskState.DisabledByUser, true, false)]
    [InlineData(StartupTaskState.Enabled, false, false)]
    [InlineData(StartupTaskState.EnabledByPolicy, false, true)]
    public void Changing_returns_the_state_windows_ended_up_with(StartupTaskState state, bool requested, bool expected)
    {
        Assert.Equal(expected, new PackagedStartupService(new FakeStartupTask(state)).SetEnabled(requested));
    }

    [Fact]
    public void Tests_do_not_run_as_a_package()
    {
        Assert.False(PackageIdentity.IsPackaged);
    }

    // Mirrors Windows: an app can undo only its own choice, never the user's or a policy.
    private sealed class FakeStartupTask(StartupTaskState state) : IPackagedStartupTask
    {
        public StartupTaskState State { get; private set; } = state;

        public void RequestEnable() => State = State == StartupTaskState.Disabled ? StartupTaskState.Enabled : State;

        public void Disable() => State = State == StartupTaskState.Enabled ? StartupTaskState.Disabled : State;
    }
}
