using WallpaperChanger.App.ViewModels;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Models;
using WallpaperChanger.Core.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public sealed class UnreadableImageRotationTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly SelectiveWallpaperService wallpaper = new();

    public UnreadableImageRotationTests()
    {
        Directory.CreateDirectory(folder);
    }

    [Fact]
    public async Task Rotation_skips_an_unreadable_image_and_applies_the_next_one()
    {
        var good = CreateFile("good.jpg");
        var bad = CreateFile("bad.jpg");
        var vm = await CreateViewModelAsync(Profile("one", remaining: new[] { good, bad }));

        await vm.Monitors[0].ApplyNowAsync();

        Assert.Equal(good, wallpaper.Applied!["one"]);
        Assert.Equal(good, vm.Monitors[0].CurrentImagePath);
        Assert.False(vm.IsStatusError);
    }

    [Fact]
    public async Task Rotation_is_not_blocked_by_another_monitors_unreadable_image()
    {
        var good = CreateFile("good.jpg");
        var vm = await CreateViewModelAsync(Profile("one"), Profile("two", lastApplied: "bad-missing.jpg"));

        await vm.Monitors[0].ApplyNowAsync();

        Assert.Equal(new[] { "one" }, wallpaper.Applied!.Keys);
        Assert.Equal(good, vm.Monitors[0].CurrentImagePath);
    }

    [Fact]
    public async Task Recompose_keeps_the_readable_images()
    {
        var vm = await CreateViewModelAsync(Profile("one", lastApplied: "good.jpg"), Profile("two", lastApplied: "bad.jpg"));

        await vm.RecomposeAsync();

        Assert.Equal(new[] { "one" }, wallpaper.Applied!.Keys);
    }

    [Fact]
    public async Task Recompose_leaves_the_wallpaper_alone_when_no_image_is_readable()
    {
        var vm = await CreateViewModelAsync(Profile("one", lastApplied: "bad.jpg"));

        await vm.RecomposeAsync();

        Assert.Null(wallpaper.Applied);
    }

    [Fact]
    public async Task Rotation_gives_up_after_a_few_unreadable_images_and_discards_them()
    {
        for (var index = 0; index < 10; index++)
        {
            CreateFile($"bad{index}.jpg");
        }

        var vm = await CreateViewModelAsync(Profile("one"));

        await Assert.ThrowsAsync<UnreadableImageException>(vm.Monitors[0].ApplyNowAsync);

        Assert.Equal(5, wallpaper.Attempts);
        Assert.Equal(5, vm.Monitors[0].ToProfile().RemainingImages.Count);
        Assert.True(vm.IsStatusError);
    }

    [Fact]
    public async Task Status_is_marked_as_an_error_only_for_failures()
    {
        CreateFile("good.jpg");
        var vm = await CreateViewModelAsync(Profile("one"));
        var row = vm.Monitors[0];

        row.FolderPath = Path.Combine(folder, "missing");
        await row.FolderScan;
        Assert.True(vm.IsStatusError);

        row.FolderPath = folder;
        await row.FolderScan;
        Assert.False(vm.IsStatusError);
    }

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    private string CreateFile(string name)
    {
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    private WallpaperMonitorProfile Profile(string id, string? lastApplied = null, IReadOnlyList<string>? remaining = null) =>
        new(id) { FolderPath = folder, LastAppliedImage = lastApplied, RemainingImages = remaining ?? Array.Empty<string>() };

    private async Task<MainViewModel> CreateViewModelAsync(params WallpaperMonitorProfile[] profiles)
    {
        var vm = new MainViewModel(
            new MemorySettingsStore(profiles),
            new StaticMonitorRegistry(profiles),
            wallpaper,
            profile => new ShuffleBagImagePicker(new Random(1), profile.RemainingImages),
            new NoFolderPicker());
        await vm.InitializeAsync();
        return vm;
    }

    // Behaves like the real service for files whose name starts with "bad".
    private sealed class SelectiveWallpaperService : IWallpaperService
    {
        public int Attempts { get; private set; }

        public Dictionary<string, string>? Applied { get; private set; }

        public Task ApplyAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken = default)
        {
            Attempts++;
            foreach (var (monitorId, path) in imagePathsByMonitorId)
            {
                if (Path.GetFileName(path).StartsWith("bad", StringComparison.Ordinal))
                {
                    throw new UnreadableImageException(monitorId, path);
                }
            }

            Applied = new Dictionary<string, string>(imagePathsByMonitorId);
            return Task.CompletedTask;
        }
    }

    private sealed class MemorySettingsStore(IReadOnlyList<WallpaperMonitorProfile> profiles) : ISettingsStore
    {
        public Task<IReadOnlyList<WallpaperMonitorProfile>> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(profiles);

        public Task SaveAsync(IReadOnlyCollection<WallpaperMonitorProfile> saved, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StaticMonitorRegistry(IEnumerable<WallpaperMonitorProfile> profiles) : IMonitorRegistry
    {
        public IReadOnlyList<MonitorDescriptor> GetConnectedMonitors() =>
            profiles.Select((profile, index) => new MonitorDescriptor(profile.MonitorId, profile.MonitorId, index, 0, 1, 1, index == 0)).ToArray();
    }

    private sealed class NoFolderPicker : IFolderPicker
    {
        public string? PickFolder(string? initialFolder) => null;
    }
}
