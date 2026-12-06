using WallpaperChanger.App.ViewModels;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Models;
using WallpaperChanger.Core.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class SettingsAutoSaveTests
{
    private readonly RecordingSettingsStore settings = new();

    [Fact]
    public async Task Edits_are_saved_together_without_applying_a_wallpaper()
    {
        var vm = await CreateViewModelAsync();
        var row = vm.Monitors[0];

        row.FolderPath = "C:/Wallpapers";
        row.IntervalValue = 45;
        row.IntervalUnit = "hours";

        Assert.True(await WpfTestHost.WaitUntilAsync(() => settings.Saves.Count > 0), "The edits were not saved.");
        await Task.Delay(200);
        var saved = Assert.Single(Assert.Single(settings.Saves));
        Assert.Equal("C:/Wallpapers", saved.FolderPath);
        Assert.Equal(45, saved.IntervalValue);
        Assert.Equal("hours", saved.IntervalUnit);
    }

    [Fact]
    public async Task Loading_settings_does_not_save_them_again()
    {
        await CreateViewModelAsync();

        await Task.Delay(200);

        Assert.Empty(settings.Saves);
    }

    [Fact]
    public async Task A_failed_save_is_reported()
    {
        var vm = await CreateViewModelAsync();
        settings.Failure = new IOException("disk full");

        vm.Monitors[0].IntervalValue = 45;

        Assert.True(await WpfTestHost.WaitUntilAsync(() => vm.StatusMessage == "disk full"), "The failure was not reported.");
        Assert.True(vm.IsStatusError);
    }

    private async Task<MainViewModel> CreateViewModelAsync()
    {
        var vm = new MainViewModel(
            settings,
            new SingleMonitorRegistry(),
            new NoWallpaperService(),
            _ => new ShuffleBagImagePicker(new Random(1)),
            new NoFolderPicker(),
            saveDelay: TimeSpan.FromMilliseconds(50));
        await vm.InitializeAsync();
        return vm;
    }

    private sealed class RecordingSettingsStore : ISettingsStore
    {
        public List<IReadOnlyCollection<WallpaperMonitorProfile>> Saves { get; } = new();

        public Exception? Failure { get; set; }

        public Task<IReadOnlyList<WallpaperMonitorProfile>> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WallpaperMonitorProfile>>(Array.Empty<WallpaperMonitorProfile>());

        public Task SaveAsync(IReadOnlyCollection<WallpaperMonitorProfile> profiles, CancellationToken cancellationToken = default)
        {
            if (Failure is not null)
            {
                return Task.FromException(Failure);
            }

            Saves.Add(profiles);
            return Task.CompletedTask;
        }
    }

    private sealed class SingleMonitorRegistry : IMonitorRegistry
    {
        public IReadOnlyList<MonitorDescriptor> GetConnectedMonitors() => new[] { new MonitorDescriptor("one", "one", 0, 0, 1, 1, true) };
    }

    private sealed class NoWallpaperService : IWallpaperService
    {
        public Task ApplyAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoFolderPicker : IFolderPicker
    {
        public string? PickFolder(string? initialFolder) => null;
    }
}
