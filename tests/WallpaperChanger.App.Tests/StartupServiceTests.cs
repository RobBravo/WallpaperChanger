using WallpaperChanger.App.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class StartupServiceTests
{
    [Fact]
    public void Registers_the_application_in_the_run_key_to_start_in_the_background()
    {
        var writer = new FakeRunKeyWriter();
        var service = new StartupService(writer, "WallpaperChanger", @"C:\Apps\WallpaperChanger.exe");

        service.EnsureRegistered();

        Assert.NotNull(writer.LastValue);
        Assert.Equal(("WallpaperChanger", @"""C:\Apps\WallpaperChanger.exe"" --background"), writer.LastValue.Value);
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

    private sealed class FakeRunKeyWriter : IRunKeyWriter
    {
        public (string Name, string Command)? LastValue { get; private set; }

        public void SetValue(string name, string command)
        {
            LastValue = (name, command);
        }
    }
}
