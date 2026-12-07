using System.Windows.Forms;
using WallpaperChanger.App.Services;
using WallpaperChanger.App.ViewModels;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Models;
using WallpaperChanger.Core.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public sealed class DashboardControlsTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly MemorySettingsStore settings = new();
    private readonly MemoryUiStateStore uiState = new();
    private readonly RecordingWallpaperService wallpaper = new();
    private readonly FakeStartup startup = new();

    public DashboardControlsTests()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "a.jpg"), string.Empty);
        File.WriteAllText(Path.Combine(folder, "b.jpg"), string.Empty);
    }

    [Fact]
    public async Task Monitors_are_named_by_position_and_resolution()
    {
        var vm = await CreateAsync();

        Assert.Equal(new[] { "Monitor 1 · 1080×1920", "Monitor 2 · 1920×1080" }, vm.VirtualMonitors.Select(monitor => monitor.DisplayName));
        Assert.Equal("Monitor 2 · 1920×1080", vm.Monitors.Single(row => row.MonitorId == "right").DisplayName);
        Assert.Equal("Monitor 1 · 1080×1920", vm.Monitors.Single(row => row.MonitorId == "left").DisplayName);
    }

    [Fact]
    public async Task Interval_units_are_shown_in_spanish_and_saved_with_their_original_values()
    {
        var vm = await CreateAsync();

        Assert.Equal(
            new[] { ("minutes", "minutos"), ("hours", "horas"), ("days", "días") },
            vm.Monitors[0].IntervalUnits.Select(unit => (unit.Value, unit.Label)));
    }

    [Fact]
    public async Task Pausing_stops_scheduled_changes_and_is_remembered()
    {
        Configure("right", DateTimeOffset.UtcNow.AddMinutes(-1));
        var vm = await CreateAsync();
        Assert.Equal("right", Assert.Single(vm.GetDueMonitors(DateTimeOffset.UtcNow)).MonitorId);

        vm.TogglePauseCommand.Execute(null);

        Assert.Empty(vm.GetDueMonitors(DateTimeOffset.UtcNow));
        Assert.True(uiState.State.IsPaused);
        Assert.True((await CreateAsync()).IsPaused);
    }

    [Fact]
    public async Task Next_change_text_follows_the_schedule_and_the_pause()
    {
        var next = DateTimeOffset.UtcNow.AddDays(1);
        Configure("right", next);
        var vm = await CreateAsync();
        var row = vm.Monitors.Single(row => row.MonitorId == "right");
        var changes = new List<string?>();
        row.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        Assert.StartsWith("Próximo cambio: ", row.NextRunText);
        Assert.EndsWith(next.ToLocalTime().ToString("t"), row.NextRunText);
        Assert.Equal("Sin cambios programados", vm.Monitors.Single(other => other.MonitorId == "left").NextRunText);

        vm.IsPaused = true;

        Assert.Equal("Rotación en pausa", row.NextRunText);
        Assert.Contains(nameof(row.NextRunText), changes);
    }

    [Fact]
    public async Task Next_wallpaper_changes_every_configured_monitor_and_keeps_the_proposal()
    {
        Configure("right", DateTimeOffset.UtcNow.AddDays(1));
        var vm = await CreateAsync();
        var row = vm.Monitors.Single(row => row.MonitorId == "right");
        await row.NewProposalAsync();
        var proposal = row.ProposedImagePath;

        await vm.NextWallpaperAsync();

        Assert.Equal(new[] { "right" }, wallpaper.Last!.Keys);
        Assert.Equal(proposal, row.ProposedImagePath);
        Assert.Single(row.ToProfile().RemainingImages);
        Assert.False(vm.IsStatusError);
    }

    [Fact]
    public async Task Next_wallpaper_explains_when_no_monitor_has_a_folder()
    {
        var vm = await CreateAsync();

        await vm.NextWallpaperAsync();

        Assert.Equal("Ningún monitor tiene una carpeta configurada.", vm.StatusMessage);
        Assert.True(vm.IsStatusError);
    }

    [Fact]
    public async Task Next_wallpaper_continues_with_other_monitors_and_still_reports_a_failure()
    {
        Configure("left", DateTimeOffset.UtcNow.AddDays(1));
        Configure("right", DateTimeOffset.UtcNow.AddDays(1));
        wallpaper.FailuresLeft = 1;
        var vm = await CreateAsync();

        await vm.NextWallpaperAsync();

        Assert.Single(wallpaper.Last!);
        Assert.Equal("falló", vm.StatusMessage);
        Assert.True(vm.IsStatusError);
    }

    [Fact]
    public async Task Starting_with_windows_is_on_by_default_and_can_be_turned_off_for_good()
    {
        var vm = await CreateAsync();
        Assert.True(vm.StartWithWindows);
        Assert.True(startup.Enabled);

        vm.StartWithWindows = false;
        Assert.False(startup.Enabled);

        startup.Enabled = null;
        Assert.False((await CreateAsync()).StartWithWindows);
        Assert.False(startup.Enabled);
    }

    [Fact]
    public async Task Startup_choice_is_kept_when_windows_rejects_the_change()
    {
        var vm = await CreateAsync();
        startup.Failure = new UnauthorizedAccessException("denegado");

        vm.StartWithWindows = false;

        Assert.True(vm.StartWithWindows);
        Assert.Equal("denegado", vm.StatusMessage);
    }

    [Fact]
    public async Task Startup_shows_the_state_windows_reports_instead_of_the_saved_choice()
    {
        startup.WindowsState = false;

        var vm = await CreateAsync();

        Assert.False(vm.StartWithWindows);
        Assert.False(vm.IsStatusError);
    }

    [Fact]
    public async Task Startup_turned_off_in_windows_explains_where_to_turn_it_on()
    {
        startup.WindowsState = false;
        var vm = await CreateAsync();
        var changes = new List<string?>();
        vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        vm.StartWithWindows = true;

        Assert.False(vm.StartWithWindows);
        Assert.Contains(nameof(vm.StartWithWindows), changes);
        Assert.True(vm.IsStatusError);
        Assert.Equal("Windows no permitió el cambio. Revisa Configuración > Aplicaciones > Inicio.", vm.StatusMessage);
    }

    [Fact]
    public async Task Selecting_a_monitor_keeps_the_pause_and_startup_choices()
    {
        uiState.State = new UiState(null, IsPaused: true, StartWithWindows: false);
        var vm = await CreateAsync();

        vm.SelectedVirtualMonitor = vm.VirtualMonitors[1];

        Assert.Equal(new UiState("right", IsPaused: true, StartWithWindows: false), uiState.State);
    }

    [Fact]
    public async Task State_saved_by_an_earlier_version_keeps_the_defaults()
    {
        var path = Path.Combine(folder, "ui-state.json");
        File.WriteAllText(path, """{ "SelectedMonitorId": "right" }""");

        Assert.Equal(new UiState("right", IsPaused: false, StartWithWindows: true), await new JsonUiStateStore(path).LoadAsync());
    }

    [Fact]
    public void Tray_menu_controls_the_rotation_and_reflects_its_state()
    {
        WpfTestHost.Run(async () =>
        {
            var vm = await CreateAsync();
            var opened = 0;
            using var menu = TrayMenu.Create(vm, () => opened++, () => Task.CompletedTask);
            var items = menu.Items.OfType<ToolStripMenuItem>().ToArray();
            Assert.Equal(new[] { "Abrir", "Siguiente fondo", "Pausar", "Iniciar con Windows", "Salir" }, items.Select(item => item.Text));

            items[0].PerformClick();
            Assert.Equal(1, opened);

            items[2].PerformClick();
            Assert.True(vm.IsPaused);
            Assert.Equal("Reanudar", items[2].Text);

            Assert.True(items[3].Checked);
            items[3].PerformClick();
            Assert.False(vm.StartWithWindows);
            Assert.False(items[3].Checked);
        });
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private void Configure(string monitorId, DateTimeOffset nextRunAt) =>
        settings.Profiles.Add(new WallpaperMonitorProfile(monitorId) { FolderPath = folder, NextRunAt = nextRunAt });

    private async Task<MainViewModel> CreateAsync()
    {
        var vm = new MainViewModel(
            settings,
            new TwoMonitorRegistry(),
            wallpaper,
            profile => new ShuffleBagImagePicker(new Random(1), profile.RemainingImages),
            new NoFolderPicker(),
            uiState,
            startup: startup);
        await vm.InitializeAsync();
        return vm;
    }

    private sealed class MemorySettingsStore : ISettingsStore
    {
        public List<WallpaperMonitorProfile> Profiles { get; } = new();

        public Task<IReadOnlyList<WallpaperMonitorProfile>> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WallpaperMonitorProfile>>(Profiles);

        public Task SaveAsync(IReadOnlyCollection<WallpaperMonitorProfile> profiles, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class MemoryUiStateStore : IUiStateStore
    {
        public UiState State { get; set; } = new(null);

        public Task<UiState> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(State);

        public Task SaveAsync(UiState state, CancellationToken cancellationToken = default)
        {
            State = state;
            return Task.CompletedTask;
        }
    }

    // Windows can list the primary monitor first even when another one is to its left.
    private sealed class TwoMonitorRegistry : IMonitorRegistry
    {
        public IReadOnlyList<MonitorDescriptor> GetConnectedMonitors() => new[]
        {
            new MonitorDescriptor("right", "DISPLAY1", 0, 0, 1920, 1080, true),
            new MonitorDescriptor("left", "DISPLAY2", -1080, 0, 1080, 1920, false)
        };
    }

    private sealed class RecordingWallpaperService : IWallpaperService
    {
        public int FailuresLeft { get; set; }

        public Dictionary<string, string>? Last { get; private set; }

        public Task ApplyAsync(IReadOnlyDictionary<string, string> imagePathsByMonitorId, CancellationToken cancellationToken = default)
        {
            if (FailuresLeft-- > 0)
            {
                throw new InvalidOperationException("falló");
            }

            Last = new Dictionary<string, string>(imagePathsByMonitorId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeStartup : IStartupRegistration
    {
        public bool? Enabled { get; set; }

        public Exception? Failure { get; set; }

        public bool? WindowsState { get; set; }

        public bool Restore(bool enabled) => SetEnabled(enabled);

        public bool SetEnabled(bool enabled)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            Enabled = enabled;
            return WindowsState ?? enabled;
        }
    }

    private sealed class NoFolderPicker : IFolderPicker
    {
        public string? PickFolder(string? initialFolder) => null;
    }
}
