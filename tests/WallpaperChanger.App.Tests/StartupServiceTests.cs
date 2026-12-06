using WallpaperChanger.App.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class StartupServiceTests
{
    private readonly FakeRunKeyWriter writer = new();

    [Fact]
    public void Registers_the_application_in_the_run_key_to_start_in_the_background()
    {
        CreateService().SetEnabled(true);

        Assert.Equal(@"""C:\Apps\WallpaperChanger.exe"" --background", writer.Values["WallpaperChanger"]);
    }

    [Fact]
    public void Removes_the_application_from_the_run_key()
    {
        writer.Values["WallpaperChanger"] = "old";

        CreateService().SetEnabled(false);

        Assert.Empty(writer.Values);
    }

    [Theory]
    [InlineData(true, "--background")]
    [InlineData(true, "--BACKGROUND")]
    [InlineData(false)]
    [InlineData(false, "other")]
    public void Recognizes_a_background_start(bool expected, params string[] arguments)
    {
        Assert.Equal(expected, StartupService.IsBackgroundStart(arguments));
    }

    private StartupService CreateService() => new(writer, "WallpaperChanger", @"C:\Apps\WallpaperChanger.exe");

    private sealed class FakeRunKeyWriter : IRunKeyWriter
    {
        public Dictionary<string, string> Values { get; } = new();

        public void SetValue(string name, string command) => Values[name] = command;

        public void DeleteValue(string name) => Values.Remove(name);
    }
}
