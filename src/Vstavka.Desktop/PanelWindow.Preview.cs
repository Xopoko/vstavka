using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FluentIcons.Common;
using Vstavka.Core;
using Vstavka.Core.Localization;

namespace Vstavka.Desktop;

internal sealed partial class PanelWindow
{
    private readonly Border _preview = new() { Name = "ClipPreview", IsVisible = false, Margin = new Thickness(Space.Xl) };
    private ClipItem? _previewItem;
    private TextBlock? _previewSource;
    private (double Height, PixelPoint Position)? _compactPanel;

    private void ShowPreview(ClipItem item)
    {
        if (!IsOpen || _previewItem is not null || !_cards.Items.Contains(item))
            return;

        var title = item.Kind == ClipKind.Files ? Strings.Get("FilePaths") : item.TypeLabel;
        var back = PanelVisuals.IconButton(FlowDirection == FlowDirection.RightToLeft ? Symbol.ArrowRight : Symbol.ArrowLeft,
            Strings.Get("BackSetup"), () => ClosePreview());
        back.Name = "BackToCards";
        var heading = PanelVisuals.Label(title, TextSize.Subtitle);
        heading.FontWeight = FontWeight.SemiBold;
        var header = new Grid { ColumnDefinitions = new("Auto,Auto,*,Auto"), ColumnSpacing = Space.L };
        AddColumn(header, back, 0);
        AddColumn(header, heading, 1);
        var viewer = new ScrollViewer
        {
            Focusable = true, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var details = item.SourceApp;
        if (item.Kind == ClipKind.Image)
        {
            var png = _history.GetImageBytes(item);
            if (png is null || !ClipboardImageLimits.FitsPngDimensions(png) || ClipCardView.Decode(png) is not { } bitmap)
            {
                Feedback?.Invoke(Strings.Get("UnsupportedFormat"));
                return;
            }
            details = $"{bitmap.PixelSize.Width} × {bitmap.PixelSize.Height}";
            AddColumn(header, SetPreviewImage(viewer, bitmap), 3);
        }
        else
        {
            var text = item.Kind == ClipKind.Files ? string.Join(Environment.NewLine, item.Files) : item.Text;
            var label = new SelectableTextBlock
            {
                Name = "PreviewText", Text = text, TextWrapping = TextWrapping.Wrap, FlowDirection = ClipCardView.Direction(text),
                FontSize = TextSize.Body, LineHeight = TextSize.LineHeight(TextSize.Body), Margin = new Thickness(Space.L)
            };
            label.Bind(TextBlock.ForegroundProperty, label.GetResourceObservable("InkBrush"));
            label.Bind(SelectableTextBlock.SelectionBrushProperty, label.GetResourceObservable("SelectionBrush"));
            viewer.Content = label;
        }

        var metadata = PanelVisuals.Label(details, TextSize.Caption, "MutedBrush");
        if (item.Kind != ClipKind.Image)
            _previewSource = metadata;
        AddColumn(header, metadata, 2);
        var contents = new Grid { RowDefinitions = new("Auto,*"), RowSpacing = Space.L };
        contents.Children.Add(header);
        SetupVisuals.Add(contents, viewer, row: 1);
        _cards.SelectedItem = item;
        _previewItem = item;
        _preview.MaxWidth = item.Kind == ClipKind.Image ? double.PositiveInfinity : 820;
        _preview.Child = contents;
        _preview.IsVisible = true;
        _browser.IsVisible = false;
        UpdateLayout();

        // Expand upwards only when the clip needs more room. Keep the drawer's bottom edge in place.
        var contentHeight = viewer.Content is Image { Source: { } source }
            ? viewer.Viewport.Width * source.Size.Height / source.Size.Width
            : viewer.Extent.Height;
        ExpandPreview(contentHeight - viewer.Viewport.Height);
        viewer.Focus();
        if (viewer.Content is SelectableTextBlock block && _query.Find(block.Text) is { Index: >= 0 } match)
        {
            var hit = block.TextLayout.HitTestTextPosition(match.Index);
            viewer.Offset = new Vector(0, Math.Max(0, hit.Y - viewer.Viewport.Height / 3));
            block.SelectionStart = match.Index;
            block.SelectionEnd = match.Index + match.Length;
        }
    }

    private void ExpandPreview(double extra)
    {
        if (extra <= 0 || Screens.ScreenFromWindow(this) is not { } screen)
            return;
        var scale = screen.Scaling;
        var available = (Position.Y - screen.WorkingArea.Y) / scale;
        var growth = Math.Min(extra, Math.Min(available, screen.WorkingArea.Height * .75 / scale - Height));
        if (growth < 1)
            return;
        _compactPanel = (Height, Position);
        var top = Position.Y - (int)Math.Round(growth * scale);
        Height += growth;
        Position = new PixelPoint(Position.X, top);
        UpdateLayout();
    }

    private static Button SetPreviewImage(ScrollViewer viewer, Bitmap bitmap)
    {
        var image = new Image { Source = bitmap, Stretch = Stretch.Uniform };
        AutomationProperties.SetName(image, Strings.Get("ImagePreview"));
        image.DetachedFromVisualTree += (_, _) => bitmap.Dispose();
        viewer.Name = "PreviewImage";
        viewer.Content = image;
        viewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var button = new Button { Name = "ToggleZoom", Classes = { "panel-button", "secondary" }, Content = "100%" };
        button.Click += (_, _) =>
        {
            var actual = viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled;
            viewer.HorizontalScrollBarVisibility = viewer.VerticalScrollBarVisibility =
                actual ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            var scale = TopLevel.GetTopLevel(viewer)?.RenderScaling ?? 1;
            image.Width = actual ? bitmap.PixelSize.Width / scale : double.NaN;
            image.Height = actual ? bitmap.PixelSize.Height / scale : double.NaN;
            button.Content = actual ? Strings.Get("FitImage") : "100%";
            viewer.Focus();
        };
        return button;
    }

    private bool HandlePreviewKey(KeyEventArgs e)
    {
        if (_previewItem is null)
            return false;
        if (e.Key == Key.Escape || e.Key == Key.Space && e.KeyModifiers == KeyModifiers.None &&
            FocusManager?.GetFocusedElement() is not Button)
        {
            ClosePreview();
            e.Handled = true;
        }
        return true;
    }

    private void ClosePreview(bool restoreFocus = true)
    {
        if (_previewItem is null)
            return;
        _preview.IsVisible = false;
        _preview.Child = null;
        _previewItem = null;
        _previewSource = null;
        if (_compactPanel is { } compact)
        {
            Height = compact.Height;
            Position = compact.Position;
            _compactPanel = null;
        }
        _browser.IsVisible = true;
        if (restoreFocus && _cards.SelectedIndex < 0 && !_query.IsEmpty)
            _search.Focus(NavigationMethod.Directional);
        else if (restoreFocus)
            SelectCard(_cards.SelectedIndex);
    }
}
