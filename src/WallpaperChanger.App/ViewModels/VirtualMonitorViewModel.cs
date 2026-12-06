using WallpaperChanger.Core.Models;

namespace WallpaperChanger.App.ViewModels;

public sealed class VirtualMonitorViewModel : ObservableObject
{
    private string? currentImagePath;
    private string? proposedImagePath;

    public VirtualMonitorViewModel(
        MonitorDescriptor monitor,
        double normalizedLeft,
        double normalizedTop,
        double normalizedWidth,
        double normalizedHeight,
        string? currentImagePath = null,
        double layoutAspectRatio = 1,
        string? displayName = null)
    {
        MonitorId = monitor.Id;
        DisplayName = displayName ?? monitor.Id;
        NormalizedLeft = normalizedLeft;
        NormalizedTop = normalizedTop;
        NormalizedWidth = normalizedWidth;
        NormalizedHeight = normalizedHeight;
        IsPortrait = monitor.Height > monitor.Width;
        this.currentImagePath = currentImagePath;
        LayoutAspectRatio = layoutAspectRatio;
    }

    public string MonitorId { get; }

    public string DisplayName { get; }

    public double NormalizedLeft { get; }

    public double NormalizedTop { get; }

    public double NormalizedWidth { get; }

    public double NormalizedHeight { get; }

    public bool IsPortrait { get; }

    public double LayoutAspectRatio { get; }

    public string? CurrentImagePath
    {
        get => currentImagePath;
        internal set
        {
            if (SetProperty(ref currentImagePath, value))
            {
                OnPropertyChanged(nameof(PreviewImagePath));
            }
        }
    }

    public string? ProposedImagePath
    {
        get => proposedImagePath;
        internal set
        {
            if (SetProperty(ref proposedImagePath, value))
            {
                OnPropertyChanged(nameof(PreviewImagePath));
            }
        }
    }

    public string? PreviewImagePath => ProposedImagePath ?? CurrentImagePath;
}
