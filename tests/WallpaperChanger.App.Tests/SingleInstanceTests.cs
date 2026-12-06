using WallpaperChanger.App.Services;
using Xunit;

namespace WallpaperChanger.App.Tests;

public class SingleInstanceTests
{
    private readonly string name = $"WallpaperChanger.Tests.{Guid.NewGuid():N}";

    [Fact]
    public void Only_the_first_instance_is_primary()
    {
        using var first = new SingleInstance(name);
        using var second = new SingleInstance(name);

        Assert.True(first.IsPrimary);
        Assert.False(second.IsPrimary);
    }

    [Fact]
    public void A_new_instance_is_primary_after_the_previous_one_exits()
    {
        new SingleInstance(name).Dispose();

        using var next = new SingleInstance(name);

        Assert.True(next.IsPrimary);
    }

    [Fact]
    public void Every_activation_request_reaches_the_primary_instance()
    {
        using var activated = new SemaphoreSlim(0);
        using var first = new SingleInstance(name);
        using var second = new SingleInstance(name);
        first.OnActivationRequested(() => activated.Release());

        second.RequestActivation();
        Assert.True(activated.Wait(TimeSpan.FromSeconds(5)));

        second.RequestActivation();
        Assert.True(activated.Wait(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void A_request_made_while_the_primary_is_still_starting_is_not_lost()
    {
        using var activated = new SemaphoreSlim(0);
        using var first = new SingleInstance(name);
        using var second = new SingleInstance(name);

        second.RequestActivation();
        first.OnActivationRequested(() => activated.Release());

        Assert.True(activated.Wait(TimeSpan.FromSeconds(5)));
    }
}
