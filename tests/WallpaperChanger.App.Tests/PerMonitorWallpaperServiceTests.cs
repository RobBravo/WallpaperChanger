using System.Runtime.InteropServices;
using WallpaperChanger.App.Services;
using WallpaperChanger.Core.Abstractions;
using Xunit;

namespace WallpaperChanger.App.Tests;

public sealed class PerMonitorWallpaperServiceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly FakeGateway gateway = new();
    private readonly FakeFallback fallback = new();
    private readonly PerMonitorWallpaperService service;

    public PerMonitorWallpaperServiceTests()
    {
        Directory.CreateDirectory(folder);
        service = new PerMonitorWallpaperService(gateway, fallback);
    }

    [Fact]
    public async Task Sets_only_the_monitors_whose_image_changed()
    {
        var kept = CreateImage("kept.png");
        var changed = CreateImage("changed.png");
        gateway.Current["one"] = kept.ToUpperInvariant();

        await service.ApplyAsync(new Dictionary<string, string> { ["one"] = kept, ["two"] = changed });

        Assert.Equal(new[] { ("two", changed) }, gateway.Sets);
        Assert.True(gateway.UsesFill);
        Assert.Equal(0, fallback.ApplyCount);
    }

    [Fact]
    public async Task Keeps_a_monitor_whose_unchanged_image_was_deleted()
    {
        var deleted = Path.Combine(folder, "deleted.png");
        var changed = CreateImage("changed.png");
        gateway.Current["one"] = deleted;

        await service.ApplyAsync(new Dictionary<string, string> { ["one"] = deleted, ["two"] = changed });

        Assert.Equal(new[] { ("two", changed) }, gateway.Sets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rejects_an_unreadable_image_before_changing_any_monitor(bool fileExists)
    {
        var good = CreateImage("good.png");
        var bad = Path.Combine(folder, "bad.jpg");
        if (fileExists)
        {
            File.WriteAllText(bad, "not an image");
        }

        var exception = await Assert.ThrowsAsync<UnreadableImageException>(
            () => service.ApplyAsync(new Dictionary<string, string> { ["one"] = good, ["two"] = bad }));

        Assert.Equal("two", exception.MonitorId);
        Assert.Equal(bad, exception.ImagePath);
        Assert.Empty(gateway.Sets);
        Assert.Equal(0, fallback.ApplyCount);
    }

    [Fact]
    public async Task Uses_the_composite_wallpaper_when_the_windows_api_fails()
    {
        gateway.Failure = new COMException("not registered");
        var snapshot = new Dictionary<string, string> { ["one"] = CreateImage("one.png") };

        await service.ApplyAsync(snapshot);

        Assert.Equal(1, fallback.ApplyCount);
        Assert.Equal(snapshot, fallback.LastSnapshot);
    }

    [Fact]
    public async Task Does_the_work_away_from_the_calling_thread()
    {
        var callerThread = Environment.CurrentManagedThreadId;
        gateway.Block = new ManualResetEventSlim();

        var apply = service.ApplyAsync(new Dictionary<string, string> { ["one"] = CreateImage("one.png") });
        var returnedBeforeFinishing = !apply.IsCompleted;
        gateway.Block.Set();
        await apply;

        Assert.True(returnedBeforeFinishing);
        Assert.NotEqual(callerThread, gateway.SetThread);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string CreateImage(string name)
    {
        var path = Path.Combine(folder, name);
        using var bitmap = new System.Drawing.Bitmap(4, 4);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
    }

    private sealed class FakeGateway : IDesktopWallpaperGateway
    {
        public Dictionary<string, string> Current { get; } = new();

        public List<(string MonitorId, string Path)> Sets { get; } = new();

        public bool UsesFill { get; private set; }

        public Exception? Failure { get; set; }

        public ManualResetEventSlim? Block { get; set; }

        public int SetThread { get; private set; }

        public string? GetWallpaper(string monitorId) => Failure is null ? Current.GetValueOrDefault(monitorId) : throw Failure;

        public void SetWallpaper(string monitorId, string imagePath)
        {
            Block?.Wait(TimeSpan.FromSeconds(5));
            SetThread = Environment.CurrentManagedThreadId;
            Sets.Add((monitorId, imagePath));
        }

        public void UseFillPosition() => UsesFill = true;
    }

    [Fact]
    public async Task Without_a_fallback_the_windows_error_is_reported()
    {
        var snapshot = new Dictionary<string, string> { ["one"] = Path.Combine(folder, "any.png") };
        var failing = new PerMonitorWallpaperService(new RejectingGateway(), fallback: null);

        Assert.Equal("rejected", (await Assert.ThrowsAsync<InvalidOperationException>(() => failing.ApplyAsync(snapshot))).Message);
    }

    private sealed class RejectingGateway : IDesktopWallpaperGateway
    {
        public string? GetWallpaper(string monitorId) => throw new InvalidOperationException("rejected");

        public void SetWallpaper(string monitorId, string imagePath) => throw new InvalidOperationException("rejected");

        public void UseFillPosition() => throw new InvalidOperationException("rejected");
    }

    private sealed class FakeFallback : IWallpaperService
    {
        public int ApplyCount { get; private set; }

        public IReadOnlyDictionary<string, string>? LastSnapshot { get; private set; }

        public Task ApplyAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken = default)
        {
            ApplyCount++;
            LastSnapshot = imagePathsByMonitorId;
            return Task.CompletedTask;
        }
    }
}
