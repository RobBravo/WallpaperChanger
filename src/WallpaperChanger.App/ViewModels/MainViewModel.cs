using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows;
using WallpaperChanger.Core.Abstractions;
using WallpaperChanger.Core.Models;
using WallpaperChanger.Core.Services;
using WallpaperChanger.App.Services;

namespace WallpaperChanger.App.ViewModels;

public interface IFolderPicker
{
    string? PickFolder(string? initialFolder);
}

public sealed class MainViewModel : ObservableObject
{
    private const int MaxUnreadableImagesPerApply = 5;
    private readonly ISettingsStore settingsStore;
    private readonly IMonitorRegistry monitorRegistry;
    private readonly IWallpaperService wallpaperService;
    private readonly Func<WallpaperMonitorProfile, IImagePicker> imagePickerFactory;
    private readonly IFolderPicker folderPicker;
    private readonly IUiStateStore? uiStateStore;
    private readonly Dictionary<string, WallpaperMonitorProfile> savedProfilesById = new(StringComparer.OrdinalIgnoreCase);
    private readonly object stateLock = new();
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private readonly SemaphoreSlim uiStateSaveGate = new(1, 1);
    private readonly SemaphoreSlim snapshotApplyGate = new(1, 1);
    private readonly TimeSpan saveDelay;
    private int editVersion;
    private string? statusMessage;
    private readonly IStartupRegistration? startup;
    private bool isUiStateLoaded;
    private bool isPaused;
    private bool startWithWindows = true;
    private bool isStatusError;
    private VirtualMonitorViewModel? selectedVirtualMonitor;
    private MonitorRowViewModel? selectedMonitorRow;

    public MainViewModel(
        ISettingsStore settingsStore,
        IMonitorRegistry monitorRegistry,
        IWallpaperService wallpaperService,
        Func<WallpaperMonitorProfile, IImagePicker> imagePickerFactory,
        IFolderPicker folderPicker,
        IUiStateStore? uiStateStore = null,
        TimeSpan? saveDelay = null,
        IStartupRegistration? startup = null)
    {
        this.settingsStore = settingsStore;
        this.monitorRegistry = monitorRegistry;
        this.wallpaperService = wallpaperService;
        this.imagePickerFactory = imagePickerFactory;
        this.folderPicker = folderPicker;
        this.uiStateStore = uiStateStore;
        this.saveDelay = saveDelay ?? TimeSpan.FromMilliseconds(500);
        this.startup = startup;
        NewProposalCommand = new AsyncRelayCommand(NewProposalAsync, ReportError);
        TogglePauseCommand = new RelayCommand(() => IsPaused = !IsPaused);
        NextWallpaperCommand = new AsyncRelayCommand(NextWallpaperAsync, ReportError);
    }

    public ObservableCollection<MonitorRowViewModel> Monitors { get; } = new();

    public ObservableCollection<VirtualMonitorViewModel> VirtualMonitors { get; } = new();

    public VirtualMonitorViewModel? SelectedVirtualMonitor
    {
        get => selectedVirtualMonitor;
        set
        {
            if (value is null || !VirtualMonitors.Contains(value))
            {
                value = VirtualMonitors.Count > 0 ? VirtualMonitors[0] : null;
            }

            SetProperty(ref selectedVirtualMonitor, value);
            UpdateSelectedMonitorRow();
            if (value is not null)
            {
                _ = SaveUiStateAsync();
            }
        }
    }

    public MonitorRowViewModel? SelectedMonitorRow
    {
        get => selectedMonitorRow;
        private set => SetProperty(ref selectedMonitorRow, value);
    }

    public string? StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public bool IsStatusError
    {
        get => isStatusError;
        private set => SetProperty(ref isStatusError, value);
    }

    public bool IsPaused
    {
        get => isPaused;
        set
        {
            if (!SetProperty(ref isPaused, value))
            {
                return;
            }

            OnPropertyChanged(nameof(PauseActionText));
            foreach (var row in Monitors)
            {
                row.RefreshNextRunText();
            }

            _ = SaveUiStateAsync();
        }
    }

    public string PauseActionText => IsPaused ? "Reanudar" : "Pausar";

    public bool StartWithWindows
    {
        get => startWithWindows;
        set
        {
            if (value == startWithWindows)
            {
                return;
            }

            bool result;
            try
            {
                result = startup?.SetEnabled(value) ?? value;
            }
            catch (Exception exception)
            {
                ReportError(exception);
                return;
            }

            startWithWindows = result;
            // Also raised when nothing changed, so that the check box returns to the real state.
            OnPropertyChanged();
            if (result != value)
            {
                SetStatusMessage("Windows no permitió el cambio. Revisa Configuración > Aplicaciones > Inicio.", isError: true);
            }

            _ = SaveUiStateAsync();
        }
    }

    public ICommand TogglePauseCommand { get; }

    public ICommand NextWallpaperCommand { get; }

    public MonitorRowViewModel[] GetDueMonitors(DateTimeOffset now)
    {
        return IsPaused ? Array.Empty<MonitorRowViewModel>() : Monitors.Where(row => row.NextRunAt <= now).ToArray();
    }

    public async Task NextWallpaperAsync()
    {
        var rows = Monitors.Where(row => !string.IsNullOrWhiteSpace(row.FolderPath)).ToArray();
        if (rows.Length == 0)
        {
            SetStatusMessage("Ningún monitor tiene una carpeta configurada.", isError: true);
            return;
        }

        Exception? failure = null;
        foreach (var row in rows)
        {
            try
            {
                await row.ApplyNextAsync();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        }

        if (failure is not null)
        {
            ReportError(failure);
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await snapshotApplyGate.WaitAsync(cancellationToken);
        try
        {
            await InitializeAsyncCore(cancellationToken);
        }
        finally
        {
            snapshotApplyGate.Release();
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await snapshotApplyGate.WaitAsync(cancellationToken);
        try
        {
            await InitializeAsyncCore(cancellationToken);
            await RecomposeAsyncCore(cancellationToken);
        }
        finally
        {
            snapshotApplyGate.Release();
        }
    }

    public async Task RefreshAfterDisplayChangeAsync(CancellationToken cancellationToken = default)
    {
        await snapshotApplyGate.WaitAsync(cancellationToken);
        try
        {
            await SaveAsyncCore(cancellationToken);
            await InitializeAsyncCore(cancellationToken);
            await RecomposeAsyncCore(cancellationToken);
        }
        finally
        {
            snapshotApplyGate.Release();
        }
    }

    private async Task InitializeAsyncCore(CancellationToken cancellationToken)
    {
        var selectedMonitorId = SelectedVirtualMonitor?.MonitorId;
        if (!isUiStateLoaded)
        {
            var uiState = uiStateStore is null ? new UiState(null) : await uiStateStore.LoadAsync(cancellationToken);
            isUiStateLoaded = true;
            selectedMonitorId ??= uiState.SelectedMonitorId;
            ApplyUiState(uiState);
        }

        IReadOnlyList<WallpaperMonitorProfile> savedProfiles;
        try
        {
            savedProfiles = await settingsStore.LoadAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            savedProfiles = Array.Empty<WallpaperMonitorProfile>();
            SetStatusMessage($"No se pudo cargar la configuración: {ex.Message}", isError: true);
        }
        savedProfilesById.Clear();

        foreach (var profile in savedProfiles)
        {
            if (string.IsNullOrWhiteSpace(profile.MonitorId))
            {
                continue;
            }

            savedProfilesById[profile.MonitorId] = profile;
        }

        Monitors.Clear();

        IReadOnlyList<MonitorDescriptor> monitors;
        try
        {
            monitors = monitorRegistry.GetConnectedMonitors();
        }
        catch (Exception ex)
        {
            monitors = Array.Empty<MonitorDescriptor>();
            SetStatusMessage($"No se pudieron detectar los monitores: {ex.Message}", isError: true);
        }

        // Number the monitors from left to right, as the dashboard shows them.
        var orderedMonitors = monitors.OrderBy(monitor => monitor.Left).ThenBy(monitor => monitor.Top).ToArray();
        UpdateVirtualMonitors(orderedMonitors, selectedMonitorId);

        foreach (var monitor in monitors)
        {
            var monitorId = monitor.Id;
            savedProfilesById.TryGetValue(monitorId, out var profile);
            var rowProfile = profile ?? new WallpaperMonitorProfile(monitorId);
            var row = new MonitorRowViewModel(
                this,
                rowProfile,
                imagePickerFactory(rowProfile),
                GetName(Array.IndexOf(orderedMonitors, monitor)),
                GetDisplayName(orderedMonitors, monitor));
            if (rowProfile.NextRunAt is { } nextRunAt && nextRunAt != DateTimeOffset.MaxValue && !string.IsNullOrWhiteSpace(rowProfile.FolderPath) && Directory.Exists(rowProfile.FolderPath))
            {
                row.RestoreNextRun(nextRunAt);
            }
            else
            {
                row.ScheduleNextRun();
            }
            Monitors.Add(row);
            row.StartScan(TimeSpan.Zero, isEdit: false);
        }

        UpdateSelectedMonitorRow();
    }

    private void ApplyUiState(UiState uiState)
    {
        SetProperty(ref isPaused, uiState.IsPaused, nameof(IsPaused));
        OnPropertyChanged(nameof(PauseActionText));
        SetProperty(ref startWithWindows, uiState.StartWithWindows, nameof(StartWithWindows));

        try
        {
            SetProperty(ref startWithWindows, startup?.Restore(startWithWindows) ?? startWithWindows, nameof(StartWithWindows));
        }
        catch (Exception exception)
        {
            SetStatusMessage($"No se pudo actualizar el inicio con Windows: {exception.Message}", isError: true);
        }
    }

    public ICommand NewProposalCommand { get; }

    private static string GetName(int index) => $"Monitor {index + 1}";

    private static string GetDisplayName(MonitorDescriptor[] orderedMonitors, MonitorDescriptor monitor)
    {
        return $"{GetName(Array.IndexOf(orderedMonitors, monitor))} · {monitor.Width}×{monitor.Height}";
    }

    private void UpdateVirtualMonitors(MonitorDescriptor[] monitors, string? selectedMonitorId)
    {
        SetProperty(ref selectedVirtualMonitor, null, nameof(SelectedVirtualMonitor));
        VirtualMonitors.Clear();

        if (monitors.Length == 0)
        {
            return;
        }

        var left = monitors.Min(monitor => monitor.Left);
        var top = monitors.Min(monitor => monitor.Top);
        var right = monitors.Max(monitor => monitor.Left + monitor.Width);
        var bottom = monitors.Max(monitor => monitor.Top + monitor.Height);
        var width = right - left;
        var height = bottom - top;

        foreach (var monitor in monitors)
        {
            savedProfilesById.TryGetValue(monitor.Id, out var profile);
            VirtualMonitors.Add(new VirtualMonitorViewModel(
                monitor,
                (double)(monitor.Left - left) / width,
                (double)(monitor.Top - top) / height,
                (double)monitor.Width / width,
                (double)monitor.Height / height,
                profile?.LastAppliedImage,
                (double)width / height,
                GetDisplayName(monitors, monitor)));
        }

        SelectedVirtualMonitor = VirtualMonitors.FirstOrDefault(monitor =>
            string.Equals(monitor.MonitorId, selectedMonitorId, StringComparison.OrdinalIgnoreCase))
            ?? VirtualMonitors[0];
    }

    private void UpdateSelectedMonitorRow()
    {
        SelectedMonitorRow = SelectedVirtualMonitor is null
            ? null
            : Monitors.FirstOrDefault(monitor =>
                string.Equals(monitor.MonitorId, SelectedVirtualMonitor.MonitorId, StringComparison.OrdinalIgnoreCase));
    }

    private async Task SaveUiStateAsync()
    {
        if (uiStateStore is null)
        {
            return;
        }

        await uiStateSaveGate.WaitAsync();
        try
        {
            await uiStateStore.SaveAsync(new UiState(SelectedVirtualMonitor?.MonitorId, IsPaused, StartWithWindows));
        }
        catch (IOException)
        {
            // UI state must not prevent monitor selection when local storage is unavailable.
        }
        finally
        {
            uiStateSaveGate.Release();
        }
    }

    public Task PersistAsync(CancellationToken cancellationToken = default)
    {
        return SaveAsync(cancellationToken);
    }

    public async Task RecomposeAsync(CancellationToken cancellationToken = default)
    {
        await snapshotApplyGate.WaitAsync(cancellationToken);
        try
        {
            await RecomposeAsyncCore(cancellationToken);
        }
        finally
        {
            snapshotApplyGate.Release();
        }
    }

    private Task RecomposeAsyncCore(CancellationToken cancellationToken)
    {
        var snapshot = Monitors
            .Where(monitor => !string.IsNullOrWhiteSpace(monitor.CurrentImagePath))
            .ToDictionary(monitor => monitor.MonitorId, monitor => monitor.CurrentImagePath!, StringComparer.OrdinalIgnoreCase);

        return ApplySnapshotAsync(snapshot, targetMonitorId: null, cancellationToken);
    }

    // Leaves out other monitors whose image is unreadable, so that one lost file cannot stop every rotation.
    private async Task ApplySnapshotAsync(
        Dictionary<string, string> snapshot,
        string? targetMonitorId,
        CancellationToken cancellationToken)
    {
        while (snapshot.Count > 0)
        {
            try
            {
                await wallpaperService.ApplyAsync(snapshot, cancellationToken);
                return;
            }
            catch (UnreadableImageException exception) when (
                !string.Equals(exception.MonitorId, targetMonitorId, StringComparison.OrdinalIgnoreCase)
                && snapshot.Remove(exception.MonitorId))
            {
            }
        }
    }

    private Task SaveAsync(CancellationToken cancellationToken = default)
    {
        return SaveAsyncCore(cancellationToken);
    }

    private async Task SaveAsyncCore(CancellationToken cancellationToken)
    {
        await saveGate.WaitAsync(cancellationToken);

        try
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            var rows = dispatcher is null
                ? Monitors.ToArray()
                : await dispatcher.InvokeAsync(() => Monitors.ToArray());

            IReadOnlyCollection<WallpaperMonitorProfile> profiles;
            lock (stateLock)
            {
                var profilesById = new Dictionary<string, WallpaperMonitorProfile>(savedProfilesById, StringComparer.OrdinalIgnoreCase);

                foreach (var row in rows)
                {
                    profilesById[row.MonitorId] = row.ToProfile();
                }

                savedProfilesById.Clear();
                foreach (var pair in profilesById)
                {
                    savedProfilesById[pair.Key] = pair.Value;
                }

                profiles = profilesById.Values.ToArray();
            }

            await settingsStore.SaveAsync(profiles, cancellationToken);
        }
        finally
        {
            saveGate.Release();
        }
    }

    internal async Task BrowseFolderAsync(MonitorRowViewModel row)
    {
        var selectedFolder = folderPicker.PickFolder(row.FolderPath);
        if (!string.IsNullOrWhiteSpace(selectedFolder))
        {
            row.ChangeFolder(selectedFolder, TimeSpan.Zero);
            await NewProposalAsync(row);
        }
    }

    internal void PrepareFolderChange(MonitorRowViewModel row)
    {
        row.SetProposal(null, 0, "Leyendo la carpeta…");
        SetVirtualMonitorProposal(row, null);
        row.RestoreNextRun(DateTimeOffset.MaxValue);
        _ = SaveAfterEditsAsync();
    }

    internal async Task ScanFolderAsync(MonitorRowViewModel row, TimeSpan delay, bool isEdit, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(delay, cancellationToken);
            var imagePaths = await GetImagesAsync(row, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            row.CompleteScan(imagePaths?.Length ?? 0, DescribeFolder(row, imagePaths));
            if (isEdit)
            {
                SetStatusMessage(row.ProposalStatus, isError: imagePaths is not { Length: > 0 });
                Reschedule(row);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer scan replaced this one.
        }
        catch (Exception exception)
        {
            row.CompleteScan(0, exception.Message);
            ReportError(exception);
        }
    }

    private static Task<string[]?> GetImagesAsync(MonitorRowViewModel row, CancellationToken cancellationToken = default)
    {
        var folderPath = row.FolderPath;
        var includeSubfolders = row.IncludeSubfolders;
        return Task.Run(() => ImageFolder.GetImages(folderPath, includeSubfolders, cancellationToken), cancellationToken);
    }

    private static string DescribeFolder(MonitorRowViewModel row, string[]? imagePaths) => imagePaths switch
    {
        null => $"No se encontró la carpeta de {row.Name}.",
        { Length: 0 } => $"No hay imágenes compatibles en {row.FolderPath}.",
        _ => $"Imágenes disponibles para {row.Name}: {imagePaths.Length}."
    };

    public async Task NewProposalAsync()
    {
        if (SelectedMonitorRow is null)
        {
            SetStatusMessage("No hay ningún monitor disponible; conecta uno e inténtalo de nuevo.", isError: true);
            return;
        }

        await NewProposalAsync(SelectedMonitorRow);
    }

    internal async Task NewProposalAsync(MonitorRowViewModel row)
    {
        await row.FolderScan;
        var imagePaths = await GetImagesAsync(row);
        if (imagePaths is not { Length: > 0 })
        {
            row.SetProposal(null, 0, DescribeFolder(row, imagePaths));
            SetVirtualMonitorProposal(row, null);
            SetStatusMessage(row.ProposalStatus, isError: true);
            return;
        }

        var proposedImage = imagePaths[Random.Shared.Next(imagePaths.Length)];
        row.SetProposal(proposedImage, imagePaths.Length, $"Propuesta para {row.Name}: {Path.GetFileName(proposedImage)}.");
        SetVirtualMonitorProposal(row, proposedImage);
        SetStatusMessage(row.ProposalStatus);
    }

    private void SetVirtualMonitorProposal(MonitorRowViewModel row, string? proposedImage)
    {
        var virtualMonitor = VirtualMonitors.FirstOrDefault(monitor =>
            string.Equals(monitor.MonitorId, row.MonitorId, StringComparison.OrdinalIgnoreCase));
        if (virtualMonitor is not null)
        {
            virtualMonitor.ProposedImagePath = proposedImage;
        }
    }

    internal void Reschedule(MonitorRowViewModel row)
    {
        row.ScheduleNextRun();
        _ = SaveAfterEditsAsync();
    }

    // Waits for a pause in the edits so that typing a path writes the settings file only once.
    private async Task SaveAfterEditsAsync()
    {
        var version = Interlocked.Increment(ref editVersion);
        await Task.Delay(saveDelay);
        if (version != Volatile.Read(ref editVersion))
        {
            return;
        }

        try
        {
            await snapshotApplyGate.WaitAsync();
            try
            {
                await SaveAsync();
            }
            finally
            {
                snapshotApplyGate.Release();
            }
        }
        catch (Exception exception)
        {
            ReportError(exception);
        }
    }

    internal void ReportError(Exception exception)
    {
        SetStatusMessage(exception.Message, isError: true);
    }

    internal async Task<bool> ApplyNowAsync(
        MonitorRowViewModel row,
        bool useProposal = true,
        CancellationToken cancellationToken = default)
    {
        await row.FolderScan;
        var imagePaths = await GetImagesAsync(row, cancellationToken);
        if (imagePaths is not { Length: > 0 })
        {
            row.RestoreNextRun(DateTimeOffset.MaxValue);
            SetStatusMessage(DescribeFolder(row, imagePaths), isError: true);
            return false;
        }

        var proposedImage = useProposal ? row.ProposedImagePath : null;
        var chosenImage = proposedImage ?? row.PeekNextImage(imagePaths);
        var isProposal = !string.IsNullOrWhiteSpace(proposedImage);
        await snapshotApplyGate.WaitAsync(cancellationToken);
        try
        {
            var snapshot = Monitors
                .Where(monitor => !string.IsNullOrWhiteSpace(monitor.CurrentImagePath))
                .ToDictionary(monitor => monitor.MonitorId, monitor => monitor.CurrentImagePath!, StringComparer.OrdinalIgnoreCase);
            var attemptsLeft = Math.Min(MaxUnreadableImagesPerApply, imagePaths.Length);
            while (true)
            {
                snapshot[row.MonitorId] = chosenImage;

                try
                {
                    await ApplySnapshotAsync(snapshot, row.MonitorId, cancellationToken);
                    break;
                }
                catch (Exception exception)
                {
                    if (exception is UnreadableImageException && !isProposal)
                    {
                        row.ConsumeNextImage(imagePaths);
                        if (--attemptsLeft > 0)
                        {
                            chosenImage = row.PeekNextImage(imagePaths);
                            continue;
                        }
                    }

                    SetStatusMessage(exception.Message, isError: true);
                    throw;
                }
            }

            row.CurrentImagePath = chosenImage;
            var virtualMonitor = VirtualMonitors.FirstOrDefault(monitor =>
                string.Equals(monitor.MonitorId, row.MonitorId, StringComparison.OrdinalIgnoreCase));
            if (virtualMonitor is not null)
            {
                virtualMonitor.CurrentImagePath = chosenImage;
            }
            if (isProposal)
            {
                row.SetProposal(null, imagePaths.Length, $"Se aplicó {Path.GetFileName(chosenImage)} en {row.Name}.");
                SetVirtualMonitorProposal(row, null);
            }
            else
            {
                row.ConsumeNextImage(imagePaths);
            }
        }
        finally
        {
            snapshotApplyGate.Release();
        }

        SetStatusMessage($"Se aplicó {Path.GetFileName(chosenImage)} en {row.Name}.");
        return true;
    }

    private void SetStatusMessage(string message, bool isError = false)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Update();
            return;
        }

        dispatcher.Invoke(Update);

        void Update()
        {
            IsStatusError = isError;
            StatusMessage = message;
        }
    }
}

public sealed record IntervalUnitOption(string Value, string Label);

public sealed class MonitorRowViewModel : ObservableObject
{
    private static readonly CultureInfo SpanishCulture = CultureInfo.GetCultureInfo("es");
    private readonly MainViewModel owner;
    private readonly IImagePicker imagePicker;
    private static readonly TimeSpan TypingDelay = TimeSpan.FromMilliseconds(400);
    private readonly SemaphoreSlim applyGate = new(1, 1);
    private CancellationTokenSource? scanCancellation;
    private bool isScanning;
    private bool includeSubfolders;
    private string? folderPath;
    private string? currentImagePath;
    private string? proposedImagePath;
    private string? proposedImageFileName;
    private string proposalStatus = string.Empty;
    private int imageCount;
    private int intervalValue;
    private string intervalUnit;

    public MonitorRowViewModel(MainViewModel owner, WallpaperMonitorProfile profile, IImagePicker imagePicker, string name, string displayName)
    {
        this.owner = owner;
        this.imagePicker = imagePicker;
        MonitorId = profile.MonitorId;
        Name = name;
        DisplayName = displayName;
        folderPath = profile.FolderPath;
        includeSubfolders = profile.IncludeSubfolders;
        currentImagePath = profile.LastAppliedImage;
        intervalValue = profile.IntervalValue;
        intervalUnit = profile.IntervalUnit;

        BrowseFolderCommand = new AsyncRelayCommand(BrowseFolderAsync, owner.ReportError);
        NewProposalCommand = new AsyncRelayCommand(NewProposalAsync, owner.ReportError);
        ApplyNowCommand = new AsyncRelayCommand(ApplyNowAsync, owner.ReportError);
    }

    public string MonitorId { get; }

    public string Name { get; }

    public string DisplayName { get; }

    public string? FolderPath
    {
        get => folderPath;
        set => ChangeFolder(value, TypingDelay);
    }

    public bool IncludeSubfolders
    {
        get => includeSubfolders;
        set
        {
            if (SetProperty(ref includeSubfolders, value))
            {
                owner.PrepareFolderChange(this);
                StartScan(TimeSpan.Zero, isEdit: true);
            }
        }
    }

    /// <summary>Completes when the folder has been read after the latest change.</summary>
    public Task FolderScan { get; private set; } = Task.CompletedTask;

    public bool IsScanning
    {
        get => isScanning;
        private set
        {
            if (SetProperty(ref isScanning, value))
            {
                OnPropertyChanged(nameof(ImageCountText));
                OnPropertyChanged(nameof(ProposalActionExplanation));
            }
        }
    }

    public string ImageCountText => IsScanning ? "Leyendo la carpeta…" : $"Imágenes disponibles: {ImageCount}";

    public bool CanCreateProposal => ImageCount > 0;

    public bool CanApplyProposal => ImageCount > 0;

    public string ProposalActionExplanation => CanCreateProposal || IsScanning
        ? string.Empty
        : "Elige una carpeta que contenga al menos una imagen compatible.";

    public string? CurrentImagePath
    {
        get => currentImagePath;
        internal set => SetProperty(ref currentImagePath, value);
    }

    public string? ProposedImagePath
    {
        get => proposedImagePath;
        private set => SetProperty(ref proposedImagePath, value);
    }

    public string? ProposedImageFileName
    {
        get => proposedImageFileName;
        private set => SetProperty(ref proposedImageFileName, value);
    }

    public string ProposalStatus
    {
        get => proposalStatus;
        private set => SetProperty(ref proposalStatus, value);
    }

    public int ImageCount
    {
        get => imageCount;
        private set => SetProperty(ref imageCount, value);
    }

    public int IntervalValue
    {
        get => intervalValue;
        set
        {
            if (value < 1)
            {
                value = 1;
            }

            if (SetProperty(ref intervalValue, value))
            {
                owner.Reschedule(this);
            }
        }
    }

    public string IntervalUnit
    {
        get => intervalUnit;
        set
        {
            if (SetProperty(ref intervalUnit, value))
            {
                owner.Reschedule(this);
            }
        }
    }

    public IReadOnlyList<IntervalUnitOption> IntervalUnits { get; } = new[]
    {
        new IntervalUnitOption("minutes", "minutos"),
        new IntervalUnitOption("hours", "horas"),
        new IntervalUnitOption("days", "días")
    };

    public ICommand BrowseFolderCommand { get; }

    public ICommand NewProposalCommand { get; }

    public ICommand ApplyNowCommand { get; }

    public DateTimeOffset NextRunAt
    {
        get => nextRunAt;
        private set
        {
            if (SetProperty(ref nextRunAt, value))
            {
                RefreshNextRunText();
            }
        }
    }

    public string NextRunText
    {
        get
        {
            if (NextRunAt == DateTimeOffset.MaxValue)
            {
                return "Sin cambios programados";
            }

            if (owner.IsPaused)
            {
                return "Rotación en pausa";
            }

            var localTime = NextRunAt.ToLocalTime();
            return $"Próximo cambio: {localTime.ToString("ddd d MMM", SpanishCulture)}, {localTime:t}";
        }
    }

    internal void RefreshNextRunText() => OnPropertyChanged(nameof(NextRunText));

    private DateTimeOffset nextRunAt;

    public Task BrowseFolderAsync() => owner.BrowseFolderAsync(this);

    public Task NewProposalAsync() => owner.NewProposalAsync(this);

    internal void ChangeFolder(string? newFolderPath, TimeSpan scanDelay)
    {
        if (SetProperty(ref folderPath, newFolderPath, nameof(FolderPath)))
        {
            owner.PrepareFolderChange(this);
            StartScan(scanDelay, isEdit: true);
        }
    }

    internal void StartScan(TimeSpan delay, bool isEdit)
    {
        scanCancellation?.Cancel();
        scanCancellation = new CancellationTokenSource();
        IsScanning = true;
        FolderScan = owner.ScanFolderAsync(this, delay, isEdit, scanCancellation.Token);
    }

    internal void CompleteScan(int count, string status)
    {
        SetProposal(ProposedImagePath, count, status);
        IsScanning = false;
    }

    public Task ApplyNowAsync()
    {
        return ApplyNowAndRescheduleAsync();
    }

    internal Task ApplyIfDueAsync()
    {
        return ApplyNowAndRescheduleAsync(onlyIfDue: true, useProposal: false);
    }

    internal Task ApplyNextAsync()
    {
        return ApplyNowAndRescheduleAsync(useProposal: false);
    }

    public void ScheduleNextRun()
    {
        if (string.IsNullOrWhiteSpace(FolderPath) || !Directory.Exists(FolderPath))
        {
            UpdateNextRunAt(DateTimeOffset.MaxValue);
            return;
        }

        if (IntervalValue < 1)
        {
            UpdateNextRunAt(DateTimeOffset.MaxValue);
            return;
        }

        try
        {
            UpdateNextRunAt(WallpaperScheduler.GetNextRun(DateTimeOffset.UtcNow, ToProfile()));
        }
        catch (ArgumentException)
        {
            UpdateNextRunAt(DateTimeOffset.MaxValue);
        }
    }

    private async Task ApplyNowAndRescheduleAsync(bool onlyIfDue = false, bool useProposal = true)
    {
        await applyGate.WaitAsync();

        try
        {
            if (onlyIfDue && NextRunAt > DateTimeOffset.UtcNow)
            {
                return;
            }

            var applied = await owner.ApplyNowAsync(this, useProposal);
            if (applied)
            {
                ScheduleNextRun();
            }

            await owner.PersistAsync();
        }
        finally
        {
            applyGate.Release();
        }
    }

    internal string PeekNextImage(IReadOnlyCollection<string> imagePaths)
    {
        return imagePicker.PeekNext(imagePaths);
    }

    internal void ConsumeNextImage(IReadOnlyCollection<string> imagePaths)
    {
        imagePicker.PickNext(imagePaths);
    }

    internal void SetProposal(string? imagePath, int count, string status)
    {
        ProposedImagePath = imagePath;
        ProposedImageFileName = imagePath is null ? null : Path.GetFileName(imagePath);
        ImageCount = count;
        ProposalStatus = status;
        OnPropertyChanged(nameof(ImageCountText));
        OnPropertyChanged(nameof(CanCreateProposal));
        OnPropertyChanged(nameof(CanApplyProposal));
        OnPropertyChanged(nameof(ProposalActionExplanation));
    }

    public WallpaperMonitorProfile ToProfile()
    {
        return new WallpaperMonitorProfile(MonitorId)
        {
            FolderPath = FolderPath,
            IncludeSubfolders = IncludeSubfolders,
            IntervalValue = IntervalValue,
            IntervalUnit = IntervalUnit,
            LastAppliedImage = CurrentImagePath,
            RemainingImages = imagePicker.RemainingImages,
            NextRunAt = NextRunAt
        };
    }

    internal void RestoreNextRun(DateTimeOffset nextRunAt)
    {
        UpdateNextRunAt(nextRunAt);
    }

    private void UpdateNextRunAt(DateTimeOffset nextRunAt)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            NextRunAt = nextRunAt;
            return;
        }

        dispatcher.Invoke(() => NextRunAt = nextRunAt);
    }
}

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class RelayCommand : ICommand
{
    private readonly Action execute;

    public RelayCommand(Action execute)
    {
        this.execute = execute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}

public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> execute;
    private readonly Action<Exception>? onError;

    public AsyncRelayCommand(Func<Task> execute, Action<Exception>? onError = null)
    {
        this.execute = execute;
        this.onError = onError;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => true;

    public async void Execute(object? parameter)
    {
        try
        {
            await execute();
        }
        catch (Exception ex)
        {
            onError?.Invoke(ex);
        }
    }
}
