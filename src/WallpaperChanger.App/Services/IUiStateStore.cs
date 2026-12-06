namespace WallpaperChanger.App.Services;

public sealed record UiState(string? SelectedMonitorId, bool IsPaused = false, bool StartWithWindows = true);

public interface IUiStateStore
{
    Task<UiState> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(UiState state, CancellationToken cancellationToken = default);
}
