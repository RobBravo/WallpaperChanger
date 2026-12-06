using System.Xml.Linq;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class MainWindowPresentationTests
{
    [Fact]
    public void Main_window_opens_maximized_with_the_requested_title()
    {
        var repositoryRoot = FindRepositoryRoot();
        var window = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "MainWindow.xaml"));

        Assert.Equal("WallpaperChanger - La mejor forma de gestionar tus fondos de escritorio", window.Root?.Attribute("Title")?.Value);
        Assert.Equal("Maximized", window.Root?.Attribute("WindowState")?.Value);
    }

    [Fact]
    public void Main_window_hosts_an_accessible_adaptive_monitor_canvas()
    {
        var repositoryRoot = FindRepositoryRoot();
        var canvasPath = Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "MonitorCanvasView.xaml");
        var presentation = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");

        Assert.True(File.Exists(canvasPath));

        var canvas = XDocument.Load(canvasPath);
        var canvasText = canvas.ToString();
        var window = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "MainWindow.xaml")).ToString();

        Assert.Contains("ItemsSource=\"{Binding ItemsSource, RelativeSource={RelativeSource AncestorType=UserControl}}\"", canvasText);
        Assert.Empty(canvas.Descendants(presentation + "Viewbox"));
        Assert.Single(canvas.Descendants(), element => element.Name.LocalName == "MonitorLayoutPanel");
        Assert.Contains("IsPortrait", canvasText);
        Assert.Contains("PreviewImagePath", canvasText);
        Assert.Contains("AutomationProperties.Name", canvasText);
        Assert.Contains("{Binding DisplayName}", canvasText);
        Assert.DoesNotContain("{Binding MonitorId", canvasText);
        Assert.Contains("IsSelected", canvasText);
        Assert.Contains("IsKeyboardFocusWithin", canvasText);
        Assert.Contains("KeyboardNavigation.DirectionalNavigation", canvasText);
        Assert.Contains("Seleccionado", canvasText);
        Assert.Contains("BorderThickness", canvasText);
        Assert.Contains("ItemsSource=\"{Binding VirtualMonitors}\"", window);
        Assert.Contains("SelectedMonitor=\"{Binding SelectedVirtualMonitor, Mode=TwoWay}\"", window);
    }

    [Fact]
    public void Monitor_canvas_shows_its_empty_preview_message_when_image_loading_fails()
    {
        var repositoryRoot = FindRepositoryRoot();
        var canvas = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "MonitorCanvasView.xaml"));
        var presentation = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        var x = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");

        var image = Assert.Single(canvas.Descendants(presentation + "Image"));
        Assert.Contains(image.Attributes(), attribute => attribute.Name.LocalName == "PreviewImage.Path");

        var fallback = Assert.Single(
            canvas.Descendants(presentation + "TextBlock"),
            element => element.Attribute(x + "Name")?.Value == "PreviewFallback");
        Assert.Equal("Sin vista previa", fallback.Attribute("Text")?.Value);
        Assert.Contains("Source, ElementName=PreviewImage", fallback.ToString());
    }

    [Fact]
    public void Dashboard_exposes_proposal_controls_and_details()
    {
        var repositoryRoot = FindRepositoryRoot();
        var panel = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "SelectedMonitorPanel.xaml")).ToString();
        var canvas = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "MonitorCanvasView.xaml")).ToString();

        Assert.Contains("NewProposalCommand", panel);
        Assert.Contains("ImageCount", panel);
        Assert.Contains("ProposedImageFileName", panel);
        Assert.DoesNotContain("ProposalStatus", panel);
        Assert.Contains("PreviewImagePath", canvas);
    }

    [Fact]
    public void Main_window_hosts_a_selected_monitor_panel_with_safe_proposal_controls()
    {
        var repositoryRoot = FindRepositoryRoot();
        var panelPath = Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "SelectedMonitorPanel.xaml");
        var window = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "MainWindow.xaml")).ToString();

        Assert.True(File.Exists(panelPath));

        var panel = XDocument.Load(panelPath).ToString();

        Assert.Contains("SelectedMonitorRow", window);
        Assert.DoesNotContain("MonitorRowView", window);
        Assert.Contains("FolderPath", panel);
        Assert.Contains("BrowseFolderCommand", panel);
        Assert.Contains("ImageCount", panel);
        Assert.Contains("ProposedImageFileName", panel);
        Assert.Contains("{Binding IntervalValue, UpdateSourceTrigger=PropertyChanged}", panel);
        Assert.Contains("NewProposalCommand", panel);
        Assert.Contains("ApplyNowCommand", panel);
        Assert.Contains("CanCreateProposal", panel);
        Assert.Contains("CanApplyProposal", panel);
        Assert.Contains("ProposalActionExplanation", panel);
        Assert.Contains("PreviewImage.Path=\"{Binding ProposedImagePath}\"", panel);
    }

    [Fact]
    public void Selected_monitor_panel_shows_the_thumbnail_fallback_only_when_no_thumbnail_is_loaded()
    {
        var repositoryRoot = FindRepositoryRoot();
        var panel = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "SelectedMonitorPanel.xaml"));
        var presentation = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        var x = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");

        var fallback = Assert.Single(
            panel.Descendants(presentation + "TextBlock"),
            element => element.Attribute(x + "Name")?.Value == "ProposalFallback");
        var triggers = string.Concat(fallback.Descendants(presentation + "DataTrigger").Select(element => element.ToString()));

        Assert.Contains("Source, ElementName=ProposalPreview", triggers);
        Assert.Contains("{x:Null}", triggers);
        Assert.Contains("Visibility", triggers);
    }

    [Fact]
    public void Monitor_canvas_binds_preview_to_the_view_model_preview_path()
    {
        var repositoryRoot = FindRepositoryRoot();
        var canvas = XDocument.Load(Path.Combine(repositoryRoot, "src", "WallpaperChanger.App", "Views", "MonitorCanvasView.xaml"));
        var presentation = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");

        var image = Assert.Single(canvas.Descendants(presentation + "Image"));

        var path = Assert.Single(image.Attributes(), attribute => attribute.Name.LocalName == "PreviewImage.Path");
        Assert.Equal("{Binding PreviewImagePath}", path.Value);
        Assert.Null(image.Attribute("Source"));
        Assert.Empty(canvas.Descendants(presentation + "PriorityBinding"));
    }

    [Fact]
    public void Status_message_uses_the_error_color_only_for_errors()
    {
        var window = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "WallpaperChanger.App", "MainWindow.xaml"));
        var presentation = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");

        var status = Assert.Single(
            window.Descendants(presentation + "TextBlock"),
            element => element.Attribute("Text")?.Value == "{Binding StatusMessage}");
        Assert.Null(status.Attribute("Foreground"));
        var trigger = Assert.Single(status.Descendants(presentation + "DataTrigger"));
        Assert.Equal("{Binding IsStatusError}", trigger.Attribute("Binding")?.Value);
    }

    [Theory]
    [InlineData("MainWindow.xaml")]
    [InlineData("Views/MonitorCanvasView.xaml")]
    [InlineData("Views/SelectedMonitorPanel.xaml")]
    public void Views_take_their_surface_and_text_colors_from_the_windows_theme(string view)
    {
        var app = Path.Combine(FindRepositoryRoot(), "src", "WallpaperChanger.App");
        Assert.Equal("System", XDocument.Load(Path.Combine(app, "App.xaml")).Root?.Attribute("ThemeMode")?.Value);

        // The caption over each wallpaper preview is the exception: white on a dark strip in both themes.
        var colors = XDocument.Load(Path.Combine(app, view)).Descendants()
            .SelectMany(element => element.Attributes())
            .Where(attribute => attribute.Name.LocalName is "Background" or "Foreground" or "BorderBrush" or "Stroke")
            .Select(attribute => attribute.Value)
            .Where(value => !value.StartsWith("{DynamicResource", StringComparison.Ordinal) && value is not ("Transparent" or "White" or "#CC0F172A"));
        Assert.Empty(colors);
    }

    [Fact]
    public void Panel_fields_have_accessible_names()
    {
        var panel = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "WallpaperChanger.App", "Views", "SelectedMonitorPanel.xaml"));

        var fields = panel.Descendants().Where(element => element.Name.LocalName is "TextBox" or "ComboBox").ToArray();
        Assert.Equal(3, fields.Length);
        Assert.All(fields, field => Assert.False(string.IsNullOrWhiteSpace(field.Attribute("AutomationProperties.Name")?.Value)));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "WallpaperChanger.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
