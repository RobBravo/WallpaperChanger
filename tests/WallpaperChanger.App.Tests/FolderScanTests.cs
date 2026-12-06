using WallpaperChanger.App.ViewModels;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Models;
using WallpaperChanger.Core.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public sealed class FolderScanTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly RecordingWallpaperService wallpaper = new();

    public FolderScanTests()
    {
        Directory.CreateDirectory(Path.Combine(folder, "sub"));
        File.WriteAllText(Path.Combine(folder, "top.jpg"), string.Empty);
        File.WriteAllText(Path.Combine(folder, "sub", "inner.webp"), string.Empty);
    }

    [Fact]
    public async Task Typing_a_path_reads_only_the_final_folder()
    {
        var row = await CreateRowAsync(null);
        var counts = new List<int>();
        row.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(row.ImageCount))
            {
                counts.Add(row.ImageCount);
            }
        };

        row.FolderPath = Path.Combine(folder, "sub");
        Assert.True(row.IsScanning);
        Assert.Equal("Leyendo la carpeta…", row.ImageCountText);
        Assert.Equal(string.Empty, row.ProposalActionExplanation);
        row.FolderPath = folder;
        await row.FolderScan;

        Assert.Equal(new[] { 2 }, counts);
        Assert.False(row.IsScanning);
        Assert.Equal("Imágenes disponibles: 2", row.ImageCountText);
        Assert.NotEqual(DateTimeOffset.MaxValue, row.NextRunAt);
    }

    [Fact]
    public async Task A_replaced_scan_does_not_finish_in_place_of_the_new_one()
    {
        var row = await CreateRowAsync(null);
        row.FolderPath = Path.Combine(folder, "sub");
        var replaced = row.FolderScan;
        await Task.Delay(150);

        row.FolderPath = folder;
        await replaced;

        Assert.True(row.IsScanning);
        await row.FolderScan;
        Assert.Equal(2, row.ImageCount);
    }

    [Fact]
    public async Task The_old_schedule_does_not_run_against_an_unread_folder()
    {
        var row = await CreateRowAsync(folder);
        await row.FolderScan;
        Assert.NotEqual(DateTimeOffset.MaxValue, row.NextRunAt);

        row.FolderPath = Path.Combine(folder, "sub");

        Assert.Equal(DateTimeOffset.MaxValue, row.NextRunAt);
    }

    [Fact]
    public async Task Excluding_subfolders_updates_the_count_the_profile_and_the_rotation()
    {
        var row = await CreateRowAsync(folder);
        await row.FolderScan;
        Assert.Equal(2, row.ImageCount);

        row.IncludeSubfolders = false;
        await row.FolderScan;

        Assert.Equal(1, row.ImageCount);
        Assert.False(row.ToProfile().IncludeSubfolders);
        for (var index = 0; index < 3; index++)
        {
            await row.ApplyNowAsync();
            Assert.Equal("top.jpg", Path.GetFileName(wallpaper.Last));
        }
    }

    [Fact]
    public async Task Reading_folders_at_startup_keeps_the_saved_schedule()
    {
        var next = DateTimeOffset.UtcNow.AddHours(3);
        var row = await CreateRowAsync(folder, next);

        await row.FolderScan;

        Assert.Equal(2, row.ImageCount);
        Assert.Equal(next, row.NextRunAt);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private async Task<MonitorRowViewModel> CreateRowAsync(string? folderPath, DateTimeOffset? nextRunAt = null)
    {
        var vm = new MainViewModel(
            new StaticSettingsStore(new WallpaperMonitorProfile("one") { FolderPath = folderPath, NextRunAt = nextRunAt }),
            new SingleMonitorRegistry(),
            wallpaper,
            profile => new ShuffleBagImagePicker(new Random(1), profile.RemainingImages),
            new NoFolderPicker());
        await vm.InitializeAsync();
        return vm.Monitors[0];
    }

    private sealed class StaticSettingsStore(WallpaperMonitorProfile profile) : ISettingsStore
    {
        public Task<IReadOnlyList<WallpaperMonitorProfile>> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WallpaperMonitorProfile>>(new[] { profile });

        public Task SaveAsync(IReadOnlyCollection<WallpaperMonitorProfile> profiles, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SingleMonitorRegistry : IMonitorRegistry
    {
        public IReadOnlyList<MonitorDescriptor> GetConnectedMonitors() => new[] { new MonitorDescriptor("one", "one", 0, 0, 1, 1, true) };
    }

    private sealed class RecordingWallpaperService : IWallpaperService
    {
        public string? Last { get; private set; }

        public Task ApplyAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken = default)
        {
            Last = imagePathsByMonitorId["one"];
            return Task.CompletedTask;
        }
    }

    private sealed class NoFolderPicker : IFolderPicker
    {
        public string? PickFolder(string? initialFolder) => null;
    }
}
