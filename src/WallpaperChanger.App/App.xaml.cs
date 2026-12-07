using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using WallpaperChanger.App.Services;
using WallpaperChanger.App.ViewModels;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Services;

namespace WallpaperChanger.App;

public partial class App : System.Windows.Application
{
    private SingleInstance? singleInstance;
    private MainViewModel? viewModel;
    private TrayIconService? trayIconService;
    private WallpaperRotationService? rotationService;
    private CoalescedAction? displayRefresh;

    protected override async void OnStartup(StartupEventArgs e)
    {
        SetThreadDpiAwarenessContext(new IntPtr(-4));

        base.OnStartup(e);

        var isBackgroundStart = StartupService.IsBackgroundStart(e.Args) || PackageIdentity.IsStartupTaskActivation();
        singleInstance = new SingleInstance("WallpaperChanger.Activate");
        if (!singleInstance.IsPrimary)
        {
            if (!isBackgroundStart)
            {
                singleInstance.RequestActivation();
            }

            Shutdown();
            return;
        }

        var executablePath = Environment.ProcessPath ?? throw new InvalidOperationException("Unable to determine the application path.");
        IStartupRegistration startupService = PackageIdentity.IsPackaged
            ? new PackagedStartupService(new WindowsStartupTask())
            : new StartupService(new CurrentUserRunKeyWriter(), "WallpaperChanger", executablePath);
        var settingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperChanger",
            "settings.json");
        var uiStatePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperChanger",
            "ui-state.json");

        var monitorRegistry = new WindowsMonitorRegistry();
        viewModel = new MainViewModel(
            new JsonSettingsStore(settingsPath),
            monitorRegistry,
            new PerMonitorWallpaperService(
                new DesktopWallpaperGateway(),
                // Windows hides the registry and AppData changes of a package from the desktop, which the fallback needs.
                PackageIdentity.IsPackaged
                    ? null
                    : new CompositeWallpaperService(
                        monitorRegistry,
                        new CompositeWallpaperRenderer(),
                        new SystemWallpaperGateway())),
            profile => new ShuffleBagImagePicker(Random.Shared, profile.RemainingImages),
            new WindowsFolderPicker(),
            new JsonUiStateStore(uiStatePath),
            startup: startupService);

        MainWindow = new MainWindow
        {
            DataContext = viewModel
        };
        trayIconService = new TrayIconService(viewModel, ShowMainWindow, ExitApplicationAsync);

        rotationService = new WallpaperRotationService(viewModel, new SystemClock());

        // Docking raises several events while Windows is still arranging the monitors.
        displayRefresh = new CoalescedAction(
            () => Dispatcher.InvokeAsync(() => viewModel.RefreshAfterDisplayChangeAsync()).Task.Unwrap(),
            TimeSpan.FromSeconds(1),
            viewModel.ReportError);

        try
        {
            await viewModel.InitializeAsync();
            rotationService.Start();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"WallpaperChanger no pudo cargar la configuración: {ex.Message}",
                "WallpaperChanger",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        if (!isBackgroundStart)
        {
            ShowMainWindow();
        }

        singleInstance.OnActivationRequested(() => Dispatcher.InvokeAsync(ShowMainWindow));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

        rotationService?.Dispose();
        rotationService = null;

        trayIconService?.Dispose();
        trayIconService = null;

        singleInstance?.Dispose();
        singleInstance = null;

        base.OnExit(e);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        displayRefresh?.Request();
    }

    private void ShowMainWindow()
    {
        if (MainWindow is MainWindow window)
        {
            window.ShowFromTray();
        }
    }

    private async Task ExitApplicationAsync()
    {
        try
        {
            if (viewModel is not null)
            {
                await viewModel.PersistAsync();
            }
        }
        catch (Exception ex)
        {
            viewModel?.ReportError(ex);
        }

        if (MainWindow is MainWindow window)
        {
            window.AllowClose = true;
            window.Close();
        }

        Shutdown();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);
}
