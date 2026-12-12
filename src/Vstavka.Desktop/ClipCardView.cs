using System.Globalization;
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
    private readonly Image _sourceImage = new() { Width = IconSize.Control, Height = IconSize.Control };
    private readonly SymbolIcon _sourceFallback = PanelVisuals.Glyph(Symbol.AppGeneric, IconSize.Control, "MutedBrush");
    private readonly Image _previewImage = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _imageFallback = PanelVisuals.Label(Strings.Get("ImagePreview"), TextSize.Caption, "MutedBrush");
    private Bitmap? _sourceBitmap;
    private Bitmap? _previewBitmap;
    private readonly TextBlock _type;
    private readonly TextBlock _source;
    private readonly Border _body = new();
    private readonly Button? _combine;
    private ClipSearch? _search;

    public ClipItem Item { get; }

    public ClipCardView(ClipItem item, DesktopHistory history, ClipSearch search,
        Action togglePin, Action preview, Action toggleCombine)
    {
        Item = item;
        _history = history;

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
        var actions = SetupVisuals.Horizontal(0, inspect);
        if (item.Kind != ClipKind.Image)
        {
            _combine = PanelVisuals.IconButton(Symbol.AddCircle, Strings.Get("AddToCombination"), toggleCombine);
            _combine.Name = "CombineClip";
            _combine.Classes.Add("card-action");
            actions.Children.Add(_combine);
        }
        var pinLabel = Strings.Get(item.IsPinned ? "Unpin" : "Pin");
        var pin = PanelVisuals.IconButton(Symbol.Pin, pinLabel, togglePin);
        pin.Content = PanelVisuals.Glyph(Symbol.Pin, IconSize.Control, item.IsPinned ? "AccentBrush" : null, item.IsPinned);
        actions.Children.Add(pin);

        var header = new Grid { ColumnDefinitions = new("20,*,Auto"), Margin = new Thickness(Space.L, 0, Space.Xs, 0) };
        var glyph = PanelVisuals.Glyph(typeIcon, IconSize.Inline, item.Kind + "TypeBrush");
        glyph.HorizontalAlignment = HorizontalAlignment.Left;
        header.Children.Add(glyph);
        AddColumn(header, _type, 1);
        AddColumn(header, actions, 2);

        UpdateSearch(search);
        Grid.SetRow(_body, 1);
        var footer = CreateFooter();
        Grid.SetRow(footer, 2);
        Content = new Grid { RowDefinitions = new("39,*,35"), Children = { header, _body, footer } };
        AutomationProperties.SetName(this, item.Title);
        AttachedToVisualTree += (_, _) => LoadBitmaps();
        DetachedFromVisualTree += (_, _) => ReleaseBitmaps();
    }

    public void ShowOrder(int order, bool combining)
    {
        if (_combine is null)
            return;
        _combine.Classes.Set("combining", combining);
        _combine.Classes.Set("chosen", order > 0);
        _combine.Content = order > 0 ? order.ToString(Strings.Culture) : PanelVisuals.Glyph(Symbol.AddCircle, IconSize.Control);
        PanelVisuals.NameButton(_combine, Strings.Get(order > 0 ? "RemoveFromCombination" : "AddToCombination"));
    }

    public void UpdateSearch(ClipSearch search)
    {
        if (_search == search)
            return;
        _search = search;
        Highlight(_type, Item.TypeLabel, search);
        Highlight(_source, string.IsNullOrWhiteSpace(Item.SourceApp) ? Strings.Get("Clipboard") : Item.SourceApp, search);
        if (Item.Kind != ClipKind.Image || _body.Child is null)
            _body.Child = CreateBody(search);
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
        var captured = Item.CapturedAt.ToLocalTime();
        var time = captured.Date == DateTime.Today ? captured.ToString("t", Strings.Culture) : captured.ToString("d", Strings.Culture);
        var details = new Grid { ColumnDefinitions = new("16,6,*,8,Auto") };
        details.Children.Add(new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { _sourceFallback, _sourceImage } });
        AddColumn(details, _source, 2);
        AddColumn(details, PanelVisuals.Label(time, TextSize.Caption, "MutedBrush"), 4);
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

    private void LoadBitmaps()
    {
        _sourceBitmap = Decode(_history.Store.GetSourceIcon(Item.SourceApp));
        _sourceImage.Source = _sourceBitmap;
        _sourceFallback.IsVisible = _sourceBitmap is null;
        if (Item.Kind == ClipKind.Image && _history.GetImageBytes(Item) is { Length: > 0 } bytes)
            _previewBitmap = Decode(bytes, maxEdge: 520);
        _previewImage.Source = _previewBitmap;
        _imageFallback.IsVisible = _previewBitmap is null;
    }

    private void ReleaseBitmaps()
    {
        _sourceImage.Source = _previewImage.Source = null;
        _sourceBitmap?.Dispose();
        _previewBitmap?.Dispose();
        _sourceBitmap = _previewBitmap = null;
    }

    internal static Bitmap? Decode(ReadOnlyMemory<byte> png, int? maxEdge = null)
    {
        if (png.IsEmpty)
            return null;
        try
        {
            using var stream = new MemoryStream(png.ToArray(), writable: false);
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
