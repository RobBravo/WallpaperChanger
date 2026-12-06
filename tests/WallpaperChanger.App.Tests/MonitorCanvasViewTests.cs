using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WallpaperChanger.App.ViewModels;
using WallpaperChanger.App.Views;
using WallpaperChanger.Core.Models;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class MonitorCanvasViewTests
{
    [Fact]
    public void Only_the_selected_card_shows_the_selected_label()
    {
        RunWithCanvas((canvas, monitors) =>
        {
            var label = Assert.Single(Descendants<TextBlock>(canvas), text => text.Text == "Seleccionado" && text.IsVisible);
            Assert.Same(monitors[1], label.DataContext);
        });
    }

    [Fact]
    public void Focus_outline_visibility_is_controlled_by_its_style()
    {
        RunWithCanvas((canvas, _) =>
        {
            var outlines = Descendants<Rectangle>(canvas).Where(rectangle => rectangle.StrokeDashArray.Count > 0).ToArray();

            Assert.Equal(2, outlines.Length);
            Assert.All(outlines, outline => Assert.Equal(
                BaseValueSource.Style,
                DependencyPropertyHelper.GetValueSource(outline, UIElement.VisibilityProperty).BaseValueSource));
        });
    }

    private static void RunWithCanvas(Action<MonitorCanvasView, VirtualMonitorViewModel[]> assert)
    {
        WpfTestHost.Run(async () =>
        {
            var monitors = new[]
            {
                new VirtualMonitorViewModel(new MonitorDescriptor("a", "a", 0, 0, 100, 100, true), 0, 0, 0.5, 1, layoutAspectRatio: 2),
                new VirtualMonitorViewModel(new MonitorDescriptor("b", "b", 100, 0, 100, 100, false), 0.5, 0, 0.5, 1, layoutAspectRatio: 2)
            };
            var canvas = new MonitorCanvasView { ItemsSource = monitors, SelectedMonitor = monitors[1] };
            var window = new Window
            {
                Content = canvas,
                Width = 800,
                Height = 500,
                Left = -20000,
                Top = -20000,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ShowActivated = false,
                ShowInTaskbar = false
            };
            window.Show();
            await Task.Delay(100);

            assert(canvas, monitors);
            window.Close();
        });
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in Descendants<T>(child))
            {
                yield return descendant;
            }
        }
    }
}
