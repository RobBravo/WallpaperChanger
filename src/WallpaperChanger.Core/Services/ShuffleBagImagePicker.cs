using WallpaperChanger.Core.Abstractions;

namespace WallpaperChanger.Core.Services;

public sealed class ShuffleBagImagePicker : IImagePicker
{
    private readonly Random _random;
    private readonly StringComparer _comparer = StringComparer.OrdinalIgnoreCase;
    private readonly List<string> _remaining = new();
    // Null while a restored bag has not yet been matched against its folder.
    private HashSet<string>? _currentSet;
    private string? _lastPickedImage;

    public ShuffleBagImagePicker(Random random)
        : this(random, null)
    {
    }

    public ShuffleBagImagePicker(Random random, IReadOnlyCollection<string>? remainingImages)
    {
        _random = random ?? throw new ArgumentNullException(nameof(random));

        if (remainingImages is { Count: > 0 })
        {
            _remaining.AddRange(remainingImages.Where(path => !string.IsNullOrWhiteSpace(path)));
        }
    }

    public string PickNext(IReadOnlyCollection<string> imagePaths)
    {
        var next = PeekNext(imagePaths);

        var index = _remaining.Count - 1;
        _remaining.RemoveAt(index);
        _lastPickedImage = next;
        return next;
    }

    public string PeekNext(IReadOnlyCollection<string> imagePaths)
    {
        ArgumentNullException.ThrowIfNull(imagePaths);

        var uniqueImages = imagePaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(_comparer)
            .ToArray();

        if (uniqueImages.Length == 0)
        {
            throw new ArgumentException("At least one image path is required.", nameof(imagePaths));
        }

        var nextSet = new HashSet<string>(uniqueImages, _comparer);
        if (_currentSet is null)
        {
            _remaining.RemoveAll(path => !nextSet.Contains(path));
            _currentSet = nextSet;
        }

        if (_remaining.Count == 0 || !_currentSet.SetEquals(nextSet))
        {
            Reload(uniqueImages, nextSet);
        }

        return _remaining[^1];
    }

    public string? LastPickedImage => _lastPickedImage;

    public IReadOnlyList<string> RemainingImages => _remaining.ToArray();

    private void Reload(IReadOnlyList<string> uniqueImages, HashSet<string> nextSet)
    {
        _remaining.Clear();
        _remaining.AddRange(uniqueImages);

        for (var i = _remaining.Count - 1; i > 0; i--)
        {
            var swapIndex = _random.Next(i + 1);
            (_remaining[i], _remaining[swapIndex]) = (_remaining[swapIndex], _remaining[i]);
        }

        _currentSet = nextSet;
    }
}
