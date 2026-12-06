using WallpaperChanger.App.ViewModels;
using WallpaperChanger.App.Views;
using WallpaperChanger.Core.Models;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class MonitorCanvasLayoutTests
{
    [Fact]
    public void CalculateBounds_centers_and_scales_normalized_cards_without_distorting_the_virtual_desktop()
    {
        var bounds = MonitorCanvasLayout.CalculateBounds(
            new System.Windows.Size(800, 800),
            layoutAspectRatio: 2,
            normalizedLeft: 0.25,
            normalizedTop: 0.25,
            normalizedWidth: 0.5,
            normalizedHeight: 0.5);

        Assert.Equal(200, bounds.X, 6);
        Assert.Equal(300, bounds.Y, 6);
        Assert.Equal(400, bounds.Width, 6);
        Assert.Equal(200, bounds.Height, 6);
    }

    [Fact]
    public void CalculateBounds_preserves_a_portrait_card_aspect_ratio()
    {
        var bounds = MonitorCanvasLayout.CalculateBounds(
            new System.Windows.Size(800, 600),
            layoutAspectRatio: 0.5,
            normalizedLeft: 0.25,
            normalizedTop: 0.25,
            normalizedWidth: 0.5,
            normalizedHeight: 0.5);

        Assert.Equal(325, bounds.X, 6);
        Assert.Equal(150, bounds.Y, 6);
        Assert.Equal(150, bounds.Width, 6);
        Assert.Equal(300, bounds.Height, 6);
    }

    [Fact]
    public void CalculateBounds_centers_the_virtual_desktop_when_height_constrains_the_layout()
    {
        var bounds = MonitorCanvasLayout.CalculateBounds(
            new System.Windows.Size(800, 300),
            layoutAspectRatio: 2,
            normalizedLeft: 0.25,
            normalizedTop: 0.25,
            normalizedWidth: 0.5,
            normalizedHeight: 0.5);

        Assert.Equal(250, bounds.X, 6);
        Assert.Equal(75, bounds.Y, 6);
        Assert.Equal(300, bounds.Width, 6);
        Assert.Equal(150, bounds.Height, 6);
    }

    [Fact]
    public void Panel_keeps_each_card_inside_its_monitor_bounds()
    {
        WpfTestHost.Run(() =>
        {
            var monitor = new VirtualMonitorViewModel(
                new MonitorDescriptor("m", "m", 0, 0, 1920, 1080, true), 0.5, 0, 0.5, 1, layoutAspectRatio: 2);
            var card = new GreedyElement { DataContext = monitor };
            var panel = new MonitorLayoutPanel();
            panel.Children.Add(card);

            panel.Measure(new System.Windows.Size(800, 800));
            panel.Arrange(new System.Windows.Rect(0, 0, 800, 800));

            Assert.Equal(400, card.ActualWidth, 6);
            Assert.Equal(400, card.ActualHeight, 6);
            return Task.CompletedTask;
        });
    }

    private sealed class GreedyElement : System.Windows.FrameworkElement
    {
        protected override System.Windows.Size MeasureOverride(System.Windows.Size availableSize) => availableSize;
    }
}
