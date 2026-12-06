using Xunit;
using WallpaperChanger.Core.Services;

namespace WallpaperChanger.Core.Tests;

public class ShuffleBagImagePickerTests
{
    [Fact]
    public void Picks_each_image_once_before_repeating()
    {
        var picker = new ShuffleBagImagePicker(new FixedRandom(0, 0, 0, 0, 0, 0));
        var images = new[] { "a.jpg", "b.jpg", "c.jpg" };

        var first = picker.PickNext(images);
        var second = picker.PickNext(images);
        var third = picker.PickNext(images);
        var fourth = picker.PickNext(images);

        Assert.Equal(3, new[] { first, second, third }.Distinct().Count());
        Assert.Equal(first, fourth);
    }

    [Fact]
    public void Peek_next_does_not_consume_the_shuffle_bag()
    {
        var picker = new ShuffleBagImagePicker(new FixedRandom(0, 0, 0));
        var images = new[] { "a.jpg", "b.jpg", "c.jpg" };

        var peeked = picker.PeekNext(images);
        var picked = picker.PickNext(images);

        Assert.Equal(peeked, picked);
    }

    [Fact]
    public void Restored_bag_finishes_its_round_before_repeating()
    {
        var images = new[] { "a.jpg", "b.jpg", "c.jpg", "d.jpg" };
        var picker = new ShuffleBagImagePicker(new Random(1), new[] { "c.jpg", "a.jpg" });

        Assert.Equal("a.jpg", picker.PickNext(images));
        Assert.Equal("c.jpg", picker.PickNext(images));
        Assert.Empty(picker.RemainingImages);
    }

    [Fact]
    public void Restored_bag_drops_images_that_left_the_folder()
    {
        var picker = new ShuffleBagImagePicker(new Random(1), new[] { "a.jpg", "deleted.jpg" });

        Assert.Equal("a.jpg", picker.PickNext(new[] { "a.jpg", "b.jpg" }));
        Assert.Empty(picker.RemainingImages);
    }

    [Fact]
    public void Restored_bag_starts_a_new_round_when_the_folder_has_none_of_its_images()
    {
        var picker = new ShuffleBagImagePicker(new Random(1), new[] { "old.jpg" });

        picker.PickNext(new[] { "a.jpg", "b.jpg", "c.jpg" });

        Assert.Equal(2, picker.RemainingImages.Count);
    }

    private sealed class FixedRandom : Random
    {
        private readonly Queue<int> _values;

        public FixedRandom(params int[] values)
        {
            _values = new Queue<int>(values);
        }

        public override int Next(int maxValue)
        {
            return _values.Count > 0 ? _values.Dequeue() % maxValue : 0;
        }
    }
}
