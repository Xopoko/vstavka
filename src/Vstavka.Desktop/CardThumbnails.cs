using Avalonia.Media.Imaging;
using Vstavka.Core;

namespace Vstavka.Desktop;

// A bitmap has one owner: either an attached card or this small pool. A recopy can
// detach and reattach a card even though its underlying image is still the same.
internal sealed class CardThumbnails(DesktopHistory history) : IDisposable
{
    internal const int Capacity = 16;
    private readonly Dictionary<ClipItem, (Bitmap Bitmap, bool PreserveAlpha)> _spare = [];
    private readonly HashSet<ClipItem> _attached = [];
    private bool _disposed;

    public Bitmap? Take(ClipItem item)
    {
        _attached.Add(item);
        if (_spare.Remove(item, out var cached))
        {
            if (cached.PreserveAlpha == item.PreserveImageAlpha)
                return cached.Bitmap;
            cached.Bitmap.Dispose();
        }
        return Decode(item);
    }

    public void Return(ClipItem item, Bitmap? bitmap, bool preserveAlpha)
    {
        _attached.Remove(item);
        if (bitmap is not null)
            Put(item, bitmap, preserveAlpha);
    }

    private Bitmap? Decode(ClipItem item) => history.GetImageBytes(item) is { Length: > 0 } png
        ? ClipCardView.Decode(png, maxEdge: 520) : null;

    private void Put(ClipItem item, Bitmap bitmap, bool preserveAlpha)
    {
        if (_disposed || preserveAlpha != item.PreserveImageAlpha || _attached.Contains(item) ||
            !history.Store.Items.Contains(item) || _spare.ContainsKey(item))
        {
            bitmap.Dispose();
            return;
        }
        if (_spare.Count == Capacity)
        {
            var victim = _spare.First();
            _spare.Remove(victim.Key);
            victim.Value.Bitmap.Dispose();
        }
        _spare.Add(item, (bitmap, preserveAlpha));
    }

    public void Prune()
    {
        foreach (var (item, cached) in _spare)
        {
            if (history.Store.Items.Contains(item) && cached.PreserveAlpha == item.PreserveImageAlpha)
                continue;
            _spare.Remove(item);
            cached.Bitmap.Dispose();
        }
    }

    public async Task PrepareAsync(IEnumerable<ClipItem> items, CancellationToken token)
    {
        foreach (var item in items)
        {
            if (token.IsCancellationRequested || _disposed)
                return;
            if (item.Kind != ClipKind.Image || _attached.Contains(item) || _spare.ContainsKey(item))
                continue;
            // A duplicate capture can change how a legacy image's alpha is interpreted.
            var preserveAlpha = item.PreserveImageAlpha;
            if (await Task.Run(() => Decode(item)) is { } bitmap)
                Put(item, bitmap, preserveAlpha);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (var cached in _spare.Values)
            cached.Bitmap.Dispose();
        _spare.Clear();
        _attached.Clear();
    }
}
