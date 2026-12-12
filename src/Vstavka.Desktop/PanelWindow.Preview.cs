using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using FluentIcons.Common;
using Vstavka.Core;
using Vstavka.Core.Localization;

namespace Vstavka.Desktop;

internal sealed partial class PanelWindow
{
    private static KeyModifiers CommandKey => OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
    private static string SubmitShortcut => OperatingSystem.IsMacOS() ? "⌘↵" : "Ctrl+Enter";
    private readonly List<ClipItem> _combination = [];
    private readonly StackPanel _combineBar = new() { IsVisible = false };
    private readonly Button _combineButton = new() { Name = "ReviewCombination", Classes = { "panel-button", "combine" } };
    private readonly Border _preview = new() { Name = "ClipPreview", IsVisible = false, Margin = new Thickness(Space.Xl) };
    private ClipItem[] _previewItems = [];
    private TextBox? _editor;
    private bool _reviewKeyHeld;

    private void EndSelection()
    {
        ClosePreview(restoreFocus: false);
        ClearCombination();
    }

    private IEnumerable<ClipCardView> RealizedCards() =>
        _cards.GetRealizedContainers().Select(container => container.FindDescendantOfType<ClipCardView>()).OfType<ClipCardView>();

    private StackPanel CreateCombineBar()
    {
        _combineBar.Orientation = Orientation.Horizontal;
        _combineBar.VerticalAlignment = VerticalAlignment.Center;
        _combineBar.Spacing = Space.S;
        _combineButton.Click += (_, _) => ShowPreview(_combination.ToArray());
        var clear = PanelVisuals.IconButton(Symbol.Dismiss, Strings.Get("ClearSelection"), () =>
        {
            ClearCombination();
            SelectCard(_cards.SelectedIndex);
        });
        clear.Name = "ClearSelection";
        clear.Width = clear.Height = clear.MinHeight = ControlSize.Compact;
        _combineBar.Children.Add(_combineButton);
        _combineBar.Children.Add(clear);
        return _combineBar;
    }

    private void ToggleCombination(ClipItem item)
    {
        if (!_history.Store.Items.Contains(item) || item.Kind == ClipKind.Image)
            return;
        if (!_combination.Remove(item))
            _combination.Add(item);
        UpdateCombination();
        SelectCard(_cards.Items.IndexOf(item));
    }

    private void ClearCombination()
    {
        if (_combination.Count == 0)
            return;
        _combination.Clear();
        UpdateCombination();
    }

    private void UpdateCombination()
    {
        var count = _combination.Count;
        _hints.IsVisible = count == 0 && Bounds.Width >= 890;
        _combineBar.IsVisible = count > 0;
        var label = $"{Strings.Get("Combine")} ({count})";
        _combineButton.Content = SetupVisuals.Horizontal(Space.M,
            new TextBlock { Text = label, FontSize = TextSize.Caption, FontWeight = FontWeight.SemiBold },
            PanelVisuals.Label(SubmitShortcut, TextSize.Caption, "MutedBrush"));
        AutomationProperties.SetName(_combineButton, label);
        foreach (var card in RealizedCards())
            card.ShowOrder(_combination.IndexOf(card.Item) + 1, count > 0);
    }

    private void ReconcileSelection()
    {
        if (_combination.Count == 0 && _previewItems.Length == 0)
            return;
        var retained = _history.Store.Items.ToHashSet();
        if (_combination.RemoveAll(item => !retained.Contains(item)) > 0)
            UpdateCombination();
        if (_previewItems.Any(item => !retained.Contains(item)))
            ClosePreview();
    }

    private void ShowPreview(ClipItem[] items)
    {
        if (items.Length == 0 || _preview.IsVisible || !IsOpen)
            return;
        var first = items[0];
        if (items.Length == 1)
        {
            if (!_history.Store.Items.Contains(first))
                return;
            if (_cards.Items.Contains(first))
                _cards.SelectedItem = first;
        }
        var image = first.Kind == ClipKind.Image;
        var title = image ? first.TypeLabel : Strings.Get("EditOnce");
        var details = items.Length > 1 ? Strings.Format("ItemsCount", items.Length)
            : first.Kind == ClipKind.Files ? Strings.Get("FilePaths") : first.SourceApp;
        Button? zoom = null;
        Control body;
        if (image)
        {
            var png = _history.GetImageBytes(first);
            if (png is null || !ClipboardImageLimits.FitsPngDimensions(png) ||
                ClipCardView.Decode(png) is not { } bitmap)
            {
                Feedback?.Invoke(Strings.Get("UnsupportedFormat"));
                return;
            }
            details = $"{bitmap.PixelSize.Width} × {bitmap.PixelSize.Height}";
            body = ImagePreview(bitmap, out zoom);
        }
        else
        {
            // Count before joining. A single file list may already exceed the clipboard text limit.
            var parts = items.SelectMany(item => item.Kind == ClipKind.Files ? item.Files : [item.Text]).ToArray();
            if (parts.Sum(part => (long)part.Length) + (parts.Length - 1L) * Environment.NewLine.Length > HistoryStore.MaxTextLength)
            {
                Feedback?.Invoke(Strings.Get("TextTooLong"));
                return;
            }
            var text = string.Join(Environment.NewLine, parts);
            _editor = new TextBox
            {
                Name = "PasteEditor", Classes = { "panel-search", "setup-input" },
                Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                FontSize = TextSize.Body, LineHeight = TextSize.LineHeight(TextSize.Body), Padding = new Thickness(Space.L),
                VerticalContentAlignment = VerticalAlignment.Top, FlowDirection = ClipCardView.Direction(text)
            };
            ScrollViewer.SetVerticalScrollBarVisibility(_editor, ScrollBarVisibility.Auto);
            AutomationProperties.SetName(_editor, title);
            body = _editor;
        }

        var back = PanelVisuals.IconButton(FlowDirection == FlowDirection.RightToLeft ? Symbol.ArrowRight : Symbol.ArrowLeft,
            Strings.Get("BackSetup"), () => ClosePreview());
        back.Name = "BackToCards";
        var heading = PanelVisuals.Label(title, TextSize.Subtitle);
        heading.FontWeight = FontWeight.SemiBold;
        var submit = SetupVisuals.Button(ClipboardOnly ? "Copy" : "Paste", SubmitPreview, "primary", "SubmitPreview");
        var actions = SetupVisuals.Horizontal(Space.L, PanelVisuals.Label(SubmitShortcut, TextSize.Caption, "MutedBrush"), submit);
        if (zoom is not null)
            actions.Children.Insert(0, zoom);
        var header = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = Space.L };
        var info = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = Space.L, ClipToBounds = true };
        AddColumn(info, heading, 0);
        AddColumn(info, PanelVisuals.Label(details, TextSize.Caption, "MutedBrush"), 1);
        AddColumn(header, back, 0);
        AddColumn(header, info, 1);
        AddColumn(header, actions, 2);
        var contents = new Grid { RowDefinitions = new("Auto,*"), RowSpacing = Space.L };
        contents.Children.Add(header);
        SetupVisuals.Add(contents, body, row: 1);
        _previewItems = items;
        _preview.Child = contents;
        _preview.IsVisible = true;
        _browser.IsVisible = false;
        UpdateLayout();
        if (_editor is { } editor)
        {
            void Validate()
            {
                submit.IsEnabled = CanSubmit(editor.Text);
                ToolTip.SetTip(submit, editor.Text?.Length > HistoryStore.MaxTextLength ? Strings.Get("TextTooLong") : null);
            }
            Validate();
            editor.TextChanging += (_, _) => Validate();
            editor.Focus(NavigationMethod.Directional);
            var match = _query.Find(editor.Text);
            if (match.Index >= 0 && items.Length == 1)
                editor.CaretIndex = match.Index;
        }
        else
            body.Focus(NavigationMethod.Directional);
    }

    private static ScrollViewer ImagePreview(Bitmap bitmap, out Button zoom)
    {
        var image = new Image { Source = bitmap, Stretch = Stretch.Uniform };
        AutomationProperties.SetName(image, Strings.Get("ImagePreview"));
        image.DetachedFromVisualTree += (_, _) => bitmap.Dispose();
        var scroller = new ScrollViewer
        {
            Name = "PreviewImage", Focusable = true, Content = image,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var button = new Button { Name = "ToggleZoom", Classes = { "panel-button", "secondary" }, Content = "100%" };
        button.Click += (_, _) =>
        {
            var actual = scroller.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled;
            scroller.HorizontalScrollBarVisibility = scroller.VerticalScrollBarVisibility =
                actual ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            var scale = TopLevel.GetTopLevel(scroller)?.RenderScaling ?? 1;
            image.Width = actual ? bitmap.PixelSize.Width / scale : double.NaN;
            image.Height = actual ? bitmap.PixelSize.Height / scale : double.NaN;
            button.Content = actual ? Strings.Get("FitImage") : "100%";
            scroller.Focus(NavigationMethod.Directional);
        };
        zoom = button;
        return scroller;
    }

    private static bool CanSubmit(string? text) => text is { Length: > 0 and <= HistoryStore.MaxTextLength } && !text.Contains('\0');

    private void SubmitPreview()
    {
        if (_previewItems.Length == 0)
            return;
        if (_editor is null)
            _ = PasteAsync(_previewItems[0], plain: false);
        else if (CanSubmit(_editor.Text))
            _ = PasteAsync(new ClipItem { Text = _editor.Text! }, plain: true);
    }

    private bool HandlePreviewKey(KeyEventArgs e)
    {
        if (!_preview.IsVisible)
            return false;
        if (e.Key == Key.Escape)
        {
            ClosePreview();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers == CommandKey)
        {
            // Holding the review shortcut must not also send the draft.
            if (!_reviewKeyHeld)
                SubmitPreview();
            e.Handled = true;
        }
        else if (_editor is null && FocusManager?.GetFocusedElement() is not Button)
        {
            if (e.Key == Key.Space)
                ClosePreview();
            else if (e.Key == Key.Enter)
                SubmitPreview();
            else
                return true;
            e.Handled = true;
        }
        return true;
    }

    private void ClosePreview(bool restoreFocus = true)
    {
        if (!_preview.IsVisible)
            return;
        _preview.IsVisible = false;
        _preview.Child = null;
        _previewItems = [];
        _editor = null;
        _reviewKeyHeld = false;
        _browser.IsVisible = true;
        if (restoreFocus)
            SelectCard(_cards.SelectedIndex);
    }
}
