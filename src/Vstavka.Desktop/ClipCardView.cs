using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using Vstavka.Core;
using Vstavka.Core.Localization;

namespace Vstavka.Desktop;

internal sealed class ClipCardView : UserControl
{
    private readonly DesktopHistory _history;
    private readonly CardThumbnails _thumbnails;
    private readonly Image _sourceImage = new() { Width = IconSize.Control, Height = IconSize.Control };
    private readonly SymbolIcon _sourceFallback = PanelVisuals.Glyph(Symbol.AppGeneric, IconSize.Control, "MutedBrush");
    private readonly Image _previewImage = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _imageFallback = PanelVisuals.Label(Strings.Get("ImagePreview"), TextSize.Caption, "MutedBrush");
    private Bitmap? _sourceBitmap;
    private Bitmap? _previewBitmap;
    private bool? _previewAlpha;
    private readonly TextBlock _type;
    private readonly TextBlock _source;
    private readonly TextBlock _time = PanelVisuals.Label("", TextSize.Caption, "MutedBrush");
    private readonly Button _pin;
    private ReadOnlyMemory<byte> _sourceIcon;
    private string? _sourceName;
    private DateTimeOffset _capturedAt;
    private bool _pinned;
    private readonly Border _body = new();
    private ClipSearch? _search;

    public ClipItem Item { get; }

    public ClipCardView(ClipItem item, DesktopHistory history, CardThumbnails thumbnails, ClipSearch search,
        Action togglePin, Action preview)
    {
        Item = item;
        _history = history;
        _thumbnails = thumbnails;

        var typeIcon = item.Kind switch
        {
            ClipKind.Link => Symbol.Link,
            ClipKind.Image => Symbol.Image,
            ClipKind.Color => Symbol.Color,
            ClipKind.Files => Symbol.Folder,
            _ => Symbol.TextAlignLeft
        };
        _type = PanelVisuals.Label("", TextSize.Caption, "MutedBrush");
        _type.FontWeight = FontWeight.SemiBold;
        _source = PanelVisuals.Label("", TextSize.Caption, "MutedBrush");
        var inspect = PanelVisuals.IconButton(Symbol.Eye, Strings.Get("Preview"), preview);
        inspect.Classes.Add("card-action");
        inspect.Name = "PreviewClip";
        _pin = PanelVisuals.IconButton(Symbol.Pin, Strings.Get("Pin"), togglePin);

        var header = new Grid { ColumnDefinitions = new("20,*,Auto"), Margin = new Thickness(Space.L, 0, Space.Xs, 0) };
        var glyph = PanelVisuals.Glyph(typeIcon, IconSize.Inline, item.Kind + "TypeBrush");
        glyph.HorizontalAlignment = HorizontalAlignment.Left;
        header.Children.Add(glyph);
        AddColumn(header, _type, 1);
        AddColumn(header, SetupVisuals.Horizontal(0, inspect, _pin), 2);

        UpdateSearch(search);
        Grid.SetRow(_body, 1);
        var footer = CreateFooter();
        Grid.SetRow(footer, 2);
        Content = new Grid { RowDefinitions = new("39,*,35"), Children = { header, _body, footer } };
        AutomationProperties.SetName(this, item.Title);
        AttachedToVisualTree += (_, _) => RefreshMetadata();
        DetachedFromVisualTree += (_, _) => ReleaseBitmaps();
    }

    public void UpdateSearch(ClipSearch search)
    {
        if (_search == search)
            return;
        _search = search;
        Highlight(_type, Item.TypeLabel, search);
        UpdateSource(search);
        if (Item.Kind != ClipKind.Image || _body.Child is null)
            _body.Child = CreateBody(search);
    }

    private void UpdateSource(ClipSearch search)
    {
        _sourceName = Item.SourceApp;
        Highlight(_source, string.IsNullOrWhiteSpace(_sourceName) ? Strings.Get("Clipboard") : _sourceName, search);
    }

    internal void RefreshMetadata()
    {
        if (_sourceName != Item.SourceApp)
            UpdateSource(_search!);
        if (_pinned != Item.IsPinned)
        {
            _pinned = Item.IsPinned;
            _pin.Content = PanelVisuals.Glyph(Symbol.Pin, IconSize.Control, _pinned ? "AccentBrush" : null, _pinned);
            PanelVisuals.NameButton(_pin, Strings.Get(_pinned ? "Unpin" : "Pin"));
        }
        if (_capturedAt != Item.CapturedAt)
        {
            _capturedAt = Item.CapturedAt;
            var captured = _capturedAt.ToLocalTime();
            _time.Text = captured.ToString(captured.Date == DateTime.Today ? "t" : "d", Strings.Culture);
        }
        var icon = _history.Store.GetSourceIcon(Item.SourceApp);
        if (!_sourceIcon.Equals(icon))
        {
            _sourceIcon = icon;
            _sourceBitmap?.Dispose();
            _sourceBitmap = Decode(icon);
            _sourceImage.Source = _sourceBitmap;
        }
        _sourceFallback.IsVisible = _sourceBitmap is null;
        if (Item.Kind == ClipKind.Image && _previewAlpha != Item.PreserveImageAlpha)
        {
            if (_previewAlpha is { } previous)
                _thumbnails.Return(Item, _previewBitmap, previous);
            _previewAlpha = Item.PreserveImageAlpha;
            _previewBitmap = _thumbnails.Take(Item);
            _previewImage.Source = _previewBitmap;
            _imageFallback.IsVisible = _previewBitmap is null;
        }
    }

    private static void Highlight(TextBlock label, string text, ClipSearch search)
    {
        label.Inlines!.Clear();
        var (index, length) = search.Find(text);
        if (index < 0)
        {
            label.Text = text;
            return;
        }

        label.Text = null;
        var offset = 0;
        // Bound the number of runs for repetitive text and single-letter searches.
        for (var i = 0; index >= 0 && i < 32; i++)
        {
            if (index > 0)
                label.Inlines.Add(text.Substring(offset, index));
            offset += index;
            var match = new Run(text.Substring(offset, length)) { FontWeight = FontWeight.SemiBold };
            match.Bind(TextElement.BackgroundProperty, label.GetResourceObservable("SelectionBrush"));
            match.Bind(TextElement.ForegroundProperty, label.GetResourceObservable("AccentBrush"));
            label.Inlines.Add(match);
            offset += length;
            (index, length) = search.Find(text.AsSpan(offset));
        }
        if (offset < text.Length)
            label.Inlines.Add(text[offset..]);
    }

    private Control CreateBody(ClipSearch search)
    {
        var margin = new Thickness(Space.L, Space.M);
        string Preview() => search.IsEmpty ? Item.Preview : search.Excerpt(Item.Text);
        switch (Item.Kind)
        {
            case ClipKind.Link:
                var title = PanelVisuals.Label(Item.Title, TextSize.Subtitle);
                title.FontWeight = FontWeight.SemiBold;
                title.FlowDirection = FlowDirection.LeftToRight;
                Highlight(title, Item.Title, search);
                return new StackPanel
                {
                    Margin = margin, Spacing = Space.M, ClipToBounds = true,
                    Children = { title, PreviewText(Preview(), 4, FlowDirection.LeftToRight, "MutedBrush", search) }
                };
            case ClipKind.Image:
                _imageFallback.HorizontalAlignment = HorizontalAlignment.Center;
                AutomationProperties.SetName(_previewImage, Strings.Get("ImagePreview"));
                var image = new Border
                {
                    Margin = new Thickness(Space.M, Space.Xs, Space.M, Space.M), CornerRadius = Radius.Control, ClipToBounds = true,
                    Child = new Grid { Children = { _previewImage, _imageFallback } }
                };
                image.Bind(Border.BackgroundProperty, image.GetResourceObservable("MediaBrush"));
                return image;
            case ClipKind.Color:
                var swatch = new Border { CornerRadius = Radius.Control, BorderThickness = new Thickness(Stroke.Hairline) };
                var hex = Item.Text.Trim();
                if (Color.TryParse(hex, out var color))
                    swatch.Background = new SolidColorBrush(color);
                else
                    swatch.Bind(Border.BackgroundProperty, swatch.GetResourceObservable("MediaBrush"));
                swatch.Bind(Border.BorderBrushProperty, swatch.GetResourceObservable("LineBrush"));
                var value = PanelVisuals.Label(hex);
                Highlight(value, hex, search);
                value.FontFamily = FontFamily.Parse("Cascadia Mono, Menlo, DejaVu Sans Mono, monospace");
                value.FlowDirection = FlowDirection.LeftToRight;
                // The value lines up with the text of the other cards, not with the swatch above it.
                value.Margin = new Thickness(Space.Xs, 0);
                Grid.SetRow(value, 1);
                return new Grid
                {
                    Margin = new Thickness(Space.M, Space.Xs, Space.M, Space.M), RowDefinitions = new("*,28"), Children = { swatch, value }
                };
            case ClipKind.Files:
                var names = new StackPanel { Margin = margin, Spacing = Space.Xs, ClipToBounds = true };
                var hits = search.IsEmpty ? [] : Item.Files.Where(path => search.Find(path).Index >= 0).Take(5).ToArray();
                // Matching paths lead, but keep the other files visible: pasting still uses the entire list.
                var paths = hits.Length == 0 ? Item.Files : hits.Concat(Item.Files.Where(path => !hits.Contains(path)));
                foreach (var path in paths.Take(5))
                {
                    var row = new Grid { ColumnDefinitions = new("20,*") };
                    var fileGlyph = PanelVisuals.Glyph(Symbol.Document, IconSize.Inline, "MutedBrush");
                    fileGlyph.HorizontalAlignment = HorizontalAlignment.Left;
                    row.Children.Add(fileGlyph);
                    var name = path.TrimEnd('/', '\\').Split(['/', '\\']).LastOrDefault();
                    var display = string.IsNullOrEmpty(name) ? path : name;
                    if (hits.Contains(path))
                        display = search.Excerpt(search.Find(display).Index >= 0 ? display : path, context: 8);
                    var label = PanelVisuals.Label(display);
                    Highlight(label, display, search);
                    label.FlowDirection = Direction(display);
                    AddColumn(row, label, 1);
                    names.Children.Add(row);
                }

                if (Item.Files.Length > 5)
                    names.Children.Add(PanelVisuals.Label(Strings.Format("FilesCount", Item.Files.Length), TextSize.Caption, "MutedBrush"));
                return names;
            default:
                var excerpt = Preview();
                var text = PreviewText(excerpt, 5, Direction(excerpt), "InkBrush", search);
                text.Margin = margin;
                return text;
        }
    }

    private Border CreateFooter()
    {
        var details = new Grid { ColumnDefinitions = new("16,6,*,8,Auto") };
        details.Children.Add(new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { _sourceFallback, _sourceImage } });
        AddColumn(details, _source, 2);
        AddColumn(details, _time, 4);
        var footer = new Border
        {
            Margin = new Thickness(Space.M, 0), Padding = new Thickness(Space.Xs, 0),
            BorderThickness = new Thickness(0, Stroke.Hairline, 0, 0),
            Child = details
        };
        footer.Bind(Border.BorderBrushProperty, footer.GetResourceObservable("LineBrush"));
        return footer;
    }

    private static TextBlock PreviewText(string text, int maxLines, FlowDirection direction, string brush, ClipSearch search)
    {
        var label = PanelVisuals.Label(text, TextSize.Body, brush);
        label.VerticalAlignment = VerticalAlignment.Top;
        label.TextWrapping = TextWrapping.Wrap;
        label.LineHeight = TextSize.LineHeight(TextSize.Body);
        label.MaxLines = maxLines;
        label.FlowDirection = direction;
        Highlight(label, text, search);
        return label;
    }

    private static void AddColumn(Grid grid, Control child, int column)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    private void ReleaseBitmaps()
    {
        _sourceImage.Source = _previewImage.Source = null;
        _sourceBitmap?.Dispose();
        if (_previewAlpha is { } alpha)
            _thumbnails.Return(Item, _previewBitmap, alpha);
        _previewAlpha = null;
        _sourceIcon = default;
        _sourceBitmap = _previewBitmap = null;
    }

    internal static Bitmap? Decode(ReadOnlyMemory<byte> png, int? maxEdge = null)
    {
        if (png.IsEmpty)
            return null;
        try
        {
            using var stream = MemoryMarshal.TryGetArray(png, out var segment)
                ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
                : new MemoryStream(png.ToArray(), writable: false);
            if (maxEdge is int pixels && ClipboardImageLimits.TryReadPngSize(png.Span, out var w, out var h))
            {
                if (!ClipboardImageLimits.FitsPixelLimit(w, h))
                    return null;
                if (Math.Max(w, h) > pixels)
                    return w >= h ? Bitmap.DecodeToWidth(stream, pixels) : Bitmap.DecodeToHeight(stream, pixels);
            }
            return new Bitmap(stream);
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    internal static FlowDirection Direction(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (System.Text.Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.UppercaseLetter or
                UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or UnicodeCategory.OtherLetter))
                continue;
            return rune.Value is >= 0x0590 and <= 0x08FF or >= 0xFB1D and <= 0xFDFF or >= 0xFE70 and <= 0xFEFC
                ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }
        return FlowDirection.LeftToRight;
    }
}
