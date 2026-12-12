using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vstavka.Core;
using Vstavka.Desktop;

internal static class PanelBenchmark
{
    // Measure the app's shortcut handler through Skia rendering. No real clipboard or platform window.
    public static void Run()
    {
        using var demo = new SetupDemo("Windows");
        var history = new DesktopHistory(demo);
        var store = history.Store;
        store.Settings.MaxItems = 504;
        store.Settings.OnboardingCompleted = true;
        var now = DateTimeOffset.UtcNow;
        var icons = new[] { "Notes", "Photos", "Browser", "Code" };
        var images = new List<ClipItem>();
        for (var i = 0; i < 504; i++)
        {
            var item = new ClipItem { CapturedAt = now.AddSeconds(-i), IsPinned = i == 0, SourceApp = icons[i % 4] };
            if (i % 4 == 1 || i == 3)
            {
                item.Kind = ClipKind.Image;
                item.ImageBytes = ImageBytes(i, i < 40);
                images.Add(item);
            }
            else
                item.Text = $"Synthetic clip {i}\n" + new string('x', 210);
            if (!store.Add(item))
                throw new InvalidOperationException("Failed to prepare benchmark history.");
        }
        foreach (var app in icons)
            store.SetSourceIcon(app, DemoSamples.SourceIcon(app));
        foreach (var color in new[] { "CollectionTeal", "CollectionBlue" })
            store.CreateCollection(color, color);

        var windows = new DesktopWindows(demo, history, animate: false, positionPanel: false);
        var panel = windows.Panel;
        panel.Width = 4072;
        history.Start();
        try
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                clips = store.Items.Count, images = images.Count, bytes = images.Sum(x => x.ImageBytes!.Length), panel.Width
            }));
            // Simulate a background launch. Both builds get the same idle interval.
            Idle(1000);
            Measure("first", 1, _ => { });
            Measure("unchanged", 30, _ => { });
            Measure("after-copy", 30, i =>
            {
                // Alternate recopying a large screenshot and a text clip so both remain on screen.
                var sample = i % 2 == 0 ? images[(i / 2) % 8] : store.Items.First(x => x.Kind == ClipKind.Text && !x.IsPinned);
                store.Add(new ClipItem
                {
                    Kind = sample.Kind, Text = sample.Text, ImageBytes = sample.ImageBytes,
                    SourceApp = sample.SourceApp, CapturedAt = now.AddSeconds(i + 1)
                });
                history.HistoryChanged();
            });
            Measure("new-text", 30, i =>
            {
                store.Add(new ClipItem { Text = $"New text {i}", SourceApp = "Notes", CapturedAt = now.AddMinutes(i + 1) });
                history.HistoryChanged();
            });
            Measure("new-screenshot", 20, i =>
            {
                store.Add(new ClipItem
                {
                    Kind = ClipKind.Image, ImageBytes = ImageBytes(1000 + i, true),
                    SourceApp = "Photos", CapturedAt = now.AddHours(i + 1)
                });
                history.HistoryChanged();
            });
            Measure("settled-screenshot", 20, i =>
            {
                store.Add(new ClipItem
                {
                    Kind = ClipKind.Image, ImageBytes = ImageBytes(2000 + i, true),
                    SourceApp = "Photos", CapturedAt = now.AddHours(i + 21)
                });
                history.HistoryChanged();
                Idle(120);
            });
        }
        finally
        {
            panel.Close();
            history.Stop();
        }

        void Measure(string scenario, int samples, Action<int> before)
        {
            var elapsed = new double[samples];
            var handler = new double[samples];
            long allocated = 0;
            for (var i = 0; i < samples; i++)
            {
                before(i);
                var bytes = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                demo.TriggerShortcut();
                handler[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                Dispatcher.UIThread.RunJobs();
                panel.UpdateLayout();
                using var frame = panel.CaptureRenderedFrame() ?? throw new InvalidOperationException("No panel frame.");
                elapsed[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
                var cards = panel.GetVisualDescendants().OfType<ListBox>().Single(x => x.Name == "Cards");
                var second = cards.ContainerFromIndex(1)?.FindDescendantOfType<ClipCardView>();
                if (!panel.IsOpen || !cards.IsKeyboardFocusWithin || !ReferenceEquals(second?.Item, store.Items[1]))
                    throw new InvalidOperationException("Panel is not ready.");
                if (cards.GetVisualDescendants().OfType<ClipCardView>().Any(card =>
                    card.Item.Kind == ClipKind.Image && !card.GetVisualDescendants().OfType<Image>()
                        .Any(image => image.Source?.Size.Width > 32)))
                    throw new InvalidOperationException("Missing image thumbnail.");
                panel.Dismiss();
                Dispatcher.UIThread.RunJobs();
            }
            Array.Sort(elapsed);
            Array.Sort(handler);
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                scenario, samples, handlerMedianMs = Math.Round(handler[samples / 2], 2),
                frameMedianMs = Math.Round(elapsed[samples / 2], 2),
                frameP95Ms = Math.Round(elapsed[(int)Math.Ceiling(samples * .95) - 1], 2),
                uiAllocatedBytes = allocated / samples
            }));
        }
    }

    private static void Idle(int milliseconds)
    {
        var frame = new DispatcherFrame();
        using var timer = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromMilliseconds(milliseconds));
        Dispatcher.UIThread.PushFrame(frame);
    }

    private static byte[] ImageBytes(int seed, bool large)
    {
        var size = large ? new PixelSize(1920, 1080) : new PixelSize(400, 260);
        using var bitmap = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using (var buffer = bitmap.Lock())
        {
            var pixels = new byte[buffer.RowBytes * size.Height];
            new Random(seed).NextBytes(pixels.AsSpan(0, 400 * 260 * 4));
            Marshal.Copy(pixels, 0, buffer.Address, pixels.Length);
        }
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }
}
