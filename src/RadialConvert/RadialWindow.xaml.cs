using System.ComponentModel;
using Path = System.IO.Path;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using RadialConvert.Core;
using RadialConvert.Core.Backends;
using RadialConvert.Services;
using ShapePath = System.Windows.Shapes.Path;

namespace RadialConvert;

public partial class RadialWindow : Window
{
    private static readonly Brush NormalBrush = new SolidColorBrush(Color.FromRgb(0x28, 0x34, 0x43));
    private static readonly Brush DisabledBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x2A, 0x30));
    private static readonly Brush EdgeBrush = new SolidColorBrush(Color.FromRgb(0x11, 0x19, 0x23));
    private static readonly Brush HighlightBrush = new SolidColorBrush(Color.FromRgb(0x14, 0x6C, 0x78));
    private static readonly Brush MutedBrush = new SolidColorBrush(Color.FromRgb(0x9B, 0xA2, 0xAA));
    private static readonly Brush HubBrush = new SolidColorBrush(Color.FromRgb(0x17, 0x21, 0x2D));
    private readonly string input;
    private readonly IReadOnlyList<Conversion> entries;
    private Dictionary<string, IConverter> backends = new(StringComparer.OrdinalIgnoreCase);
    private bool detecting = true;
    private readonly CancellationTokenSource cancellation = new();
    private readonly double origin;
    private bool expanded, busy, closing;
    private string status = "Convert";
    private string? detail;

    public RadialWindow(string input, IReadOnlyList<Conversion> entries)
    {
        InitializeComponent();
        this.input = input;
        this.entries = entries;
        ContentRendered += DetectBackends;
        origin = (entries.Count > 8 ? WheelGeometry.Outer : WheelGeometry.Primary) + 3;
        Width = Height = Wheel.Width = Wheel.Height = origin * 2;
        Draw();
        SourceInitialized += (_, _) => CursorPlacement.Place(this);
        Loaded += (_, _) =>
        {
            CursorPlacement.Place(this);
            Activate();
            Focus();
            Mouse.Capture(Wheel, CaptureMode.SubTree);
            var duration = new Duration(TimeSpan.FromMilliseconds(120));
            Zoom.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.88, 1, duration));
            Zoom.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.88, 1, duration));
            Wheel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration));
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Deactivated += (_, _) => { if (!closing) Close(); };
        PreviewMouseDown += OnPress;
    }

    private async void DetectBackends(object? sender, EventArgs e)
    {
        ContentRendered -= DetectBackends;
        var detected = await Task.Run(() => new Dictionary<string, IConverter>(StringComparer.OrdinalIgnoreCase)
        {
            ["FFmpeg"] = new FFmpegConverter(), ["ImageMagick"] = new ImageMagickConverter()
        });
        if (closing) return;
        backends = detected;
        detecting = false;
        if (entries.All(c => backends.GetValueOrDefault(c.Backend)?.Executable is null))
        {
            status = "Use winget";
            detail = InstallHint(entries[0].Backend);
        }
        Draw();
    }

    private static string InstallHint(string backend) => backend switch
    {
        "FFmpeg" => "Install FFmpeg to enable: winget install Gyan.FFmpeg",
        "ImageMagick" => "Install ImageMagick to enable: winget install ImageMagick.ImageMagick",
        _ => $"Install {backend} to enable"
    };

    private void Draw()
    {
        Wheel.Children.Clear();
        foreach (var slice in WheelGeometry.Layout(entries.Count, expanded))
        {
            bool more = slice.Index == WheelGeometry.More;
            var entry = more ? null : entries[slice.Index];
            bool available = more || backends.GetValueOrDefault(entry!.Backend)?.Executable != null;
            var normal = available ? NormalBrush : DisabledBrush;
            var path = new ShapePath { Data = Shape(slice), Fill = normal, Stroke = EdgeBrush, StrokeThickness = 1.5 };
            if (!available) path.ToolTip = detecting ? "Checking installed tools..." : InstallHint(entry!.Backend);
            path.MouseEnter += (_, _) => { if (available && !busy) path.Fill = HighlightBrush; };
            path.MouseLeave += (_, _) => path.Fill = normal;
            Wheel.Children.Add(path);
            var (x, y) = slice.Point((slice.Inner + slice.Outer) / 2, slice.Start + slice.Sweep / 2);
            Label(more ? "More" : entry!.OutputExt.ToUpperInvariant(), origin + x, origin + y,
                60, available ? Brushes.White : MutedBrush, false);
        }
        var center = new Ellipse { Width = WheelGeometry.Center * 2, Height = WheelGeometry.Center * 2, Fill = HubBrush, ToolTip = detail };
        Place(center, origin - WheelGeometry.Center, origin - WheelGeometry.Center);
        Label(status, origin, origin, 82, Brushes.White, true);
        if (busy)
        {
            double radius = WheelGeometry.Center - 3;
            var rotation = new RotateTransform();
            var ring = new Ellipse { Width = 2 * radius, Height = 2 * radius, Stroke = Brushes.Turquoise,
                StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 32, 120 },
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = rotation, IsHitTestVisible = false };
            Place(ring, origin - radius, origin - radius);
            rotation.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1))
                { RepeatBehavior = RepeatBehavior.Forever });
        }
    }

    private Geometry Shape(Slice s)
    {
        Point At(double radius, double angle)
        {
            var (x, y) = s.Point(radius, angle);
            return new(origin + x, origin + y);
        }
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(At(s.Inner, s.Start), true, true);
        ctx.LineTo(At(s.Outer, s.Start), true, false);
        // Two arcs also support a one-format matrix entry (a complete circle).
        foreach (int half in new[] { 1, 2 })
            ctx.ArcTo(At(s.Outer, s.Start + s.Sweep * half / 2), new Size(s.Outer, s.Outer), 0, false, SweepDirection.Clockwise, true, false);
        ctx.LineTo(At(s.Inner, s.Start + s.Sweep), true, false);
        foreach (int half in new[] { 1, 0 })
            ctx.ArcTo(At(s.Inner, s.Start + s.Sweep * half / 2), new Size(s.Inner, s.Inner), 0, false, SweepDirection.Counterclockwise, true, false);
        return geometry;
    }

    private void Place(UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        Wheel.Children.Add(element);
    }

    private void Label(string text, double x, double y, double width, Brush ink, bool center)
    {
        var label = new TextBlock { Text = text, Width = width, Foreground = ink, FontSize = center ? 12 : 13,
            FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, IsHitTestVisible = false };
        Place(label, x - width / 2, y - label.FontSize * 0.68);
    }

    private async void OnPress(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(Wheel);
        double x = p.X - origin, y = p.Y - origin;
        if (Math.Sqrt(x * x + y * y) < WheelGeometry.Center) return;
        var slice = WheelGeometry.Layout(entries.Count, expanded).FirstOrDefault(s => s.Contains(x, y));
        if (slice.Sweep == 0) { Close(); return; }
        if (busy || e.ChangedButton != MouseButton.Left) return;
        if (slice.Index == WheelGeometry.More) { expanded = !expanded; Draw(); return; }
        var entry = entries[slice.Index];
        var backend = backends.GetValueOrDefault(entry.Backend);
        if (backend?.Executable is null) return;
        busy = true;
        status = "Converting";
        detail = null;
        Draw();
        try
        {
            string output = await backend.ConvertAsync(input, entry, cancellation.Token);
            busy = false;
            status = "Saved";
            detail = Path.GetFileName(output);
            Draw();
            Wheel.IsEnabled = false;
            await Task.Delay(800, cancellation.Token);
            if (!closing) Close();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            busy = false;
            status = "Failed";
            detail = ex.Message;
            Draw();
        }
        finally
        {
            busy = false;
            if (closing && IsVisible) Close();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        closing = true;
        cancellation.Cancel();
        Mouse.Capture(null);
        e.Cancel = busy;
        base.OnClosing(e);
    }
}
