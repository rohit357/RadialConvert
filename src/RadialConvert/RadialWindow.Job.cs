using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using RadialConvert.Core;
using RadialConvert.Core.Backends;
using RadialConvert.Services;
using Path = System.IO.Path;

namespace RadialConvert;

public partial class RadialWindow
{
    private readonly WheelJob job = new();
    private Conversion? selected;
    private MediaProgress progress = new();
    private bool pill, canRedirect;
    private string? output, error, failureReason;
    private TextBlock? headline, estimate;
    private Ellipse? meter;
    private Button? cancel;
    private Point previousPosition;

    private async Task RunConversion(string? directory)
    {
        job.Start();
        progress = new();
        RenderJob();
        try
        {
            var listener = new Progress<MediaProgress>(value =>
            {
                if (job.State != WheelState.Converting) return;
                progress = value;
                RefreshProgress();
            });
            var backend = backends[selected!.Backend];
            output = await Task.Run(() => backend.ConvertAsync(input, selected, cancellation.Token, listener, directory));
            job.Finish(WheelState.Done);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { job.Finish(WheelState.Cancelled); }
        catch (Exception ex)
        {
            error = ex.Message;
            canRedirect = directory == null && ex is OutputAccessException;
            failureReason = ex switch
            {
                FileNotFoundException => "Source file is missing",
                OutputAccessException => "Folder is read-only",
                UnauthorizedAccessException => "Access denied",
                IOException io when (io.HResult & 0xffff) is 32 or 33 => "Source file is in use",
                IOException io when (io.HResult & 0xffff) is 112 or 39 => "Destination is full",
                ToolFailure when ex.Message.Contains("No space left", StringComparison.OrdinalIgnoreCase) => "Destination is full",
                TimeoutException => "Conversion timed out",
                _ => "Conversion failed"
            };
            job.Finish(WheelState.Failed);
        }
        RenderJob();
        if (job.State == WheelState.Cancelled) { await Task.Delay(800); if (!closing) Close(); }
        if (job.State == WheelState.Done)
        {
            int remaining = 4000;
            while (!closing && remaining > 0)
            {
                await Task.Delay(100);
                if (!IsMouseOver) remaining -= 100;
            }
            if (!closing) Close();
        }
    }

    private async void ConfirmCancel()
    {
        if (cancellation.IsCancellationRequested) return;
        if (job.RequestCancel(DateTimeOffset.UtcNow)) cancellation.Cancel();
        RefreshProgress();
        await Task.Delay(3050);
        if (!closing && job.State == WheelState.Converting) RefreshProgress();
    }

    private void RefreshProgress()
    {
        if (headline == null || estimate == null || cancel == null) return;
        headline.Text = cancellation.IsCancellationRequested ? "Cancelling…" :
            progress.Queued ? "Queued" : progress.Percent is double p ? $"{Math.Floor(p)}%" : "Converting…";
        estimate.Text = progress.Eta is TimeSpan eta ? $"ETA {eta:hh\\:mm\\:ss}" : "";
        cancel.Content = DateTimeOffset.UtcNow < job.ConfirmUntil ? "Sure?" : "×";
        if (meter != null)
        {
            const double circumference = Math.PI * 176 / 3;
            meter.StrokeDashArray = new DoubleCollection { circumference * (progress.Percent ?? 0) / 100, circumference + 1 };
        }
    }

    private void TogglePill()
    {
        if (!pill) previousPosition = new Point(Left, Top);
        pill = !pill;
        RenderJob();
        if (pill) CursorPlacement.Dock(this);
        else { Left = previousPosition.X; Top = previousPosition.Y; }
    }

    private void RenderJob()
    {
        bool running = job.State == WheelState.Converting;
        Width = pill ? 250 : 230;
        Height = pill ? 66 : 230;
        var grid = new Grid();
        var frame = new Border { Background = HubBrush, CornerRadius = new CornerRadius(pill ? 18 : 115), Child = grid };
        Content = frame;
        meter = null;
        if (!pill && running)
        {
            meter = new Ellipse { Width = 179, Height = 179, Stroke = Brushes.Turquoise, StrokeThickness = 3,
                RenderTransformOrigin = new Point(.5,.5), RenderTransform = new RotateTransform(-90) };
            grid.Children.Add(meter);
        }
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            Width = pill ? 236 : 166 };
        grid.Children.Add(stack);
        TextBlock Line(string text, int size)
        {
            var label = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = size,
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = text };
            stack.Children.Add(label);
            return label;
        }
        headline = Line(job.State switch { WheelState.Done => "✓ Saved", WheelState.Cancelled => "Cancelled",
            WheelState.Failed => failureReason ?? "Conversion failed", _ => "" }, pill ? 12 : 17);
        var name = Line(Path.GetFileName(output ?? input), 12);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        Button Action(string text, string hint, Action action)
        {
            var button = new Button { Content = text, ToolTip = hint, Padding = new Thickness(5,1,5,1), Margin = new Thickness(2,0,2,0) };
            button.Click += (_, _) => { try { action(); } catch (Exception ex) { headline.Text = "Action failed"; headline.ToolTip = ex.Message; } };
            actions.Children.Add(button);
            return button;
        }
        if (running)
        {
            estimate = Line("", 10);
            cancel = Action("×", "Confirm twice to cancel", ConfirmCancel);
            Action(pill ? "Expand" : "Hide", "Toggle compact progress", TogglePill);
            RefreshProgress();
        }
        else if (job.State == WheelState.Done)
        {
            Action("Show in folder", "Select the converted file", () => Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{output}\"")));
            Action("Open", "Open the converted file", () => Process.Start(new ProcessStartInfo(output!) { UseShellExecute = true }));
        }
        else if (job.State == WheelState.Failed)
        {
            if (pill) { TogglePill(); return; }
            name.Text = canRedirect ? "Use Documents/Converted?" : $"{selected!.Backend} could not convert this file";
            name.ToolTip = error;
            Action("Copy details", "Copy diagnostic details", () => Clipboard.SetText(error ?? "Conversion failed"));
            if (canRedirect) Action("Save there", "Retry in Documents/Converted", () => _ = RunConversion(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Converted")));
            Action("×", "Close", Close);
        }
        stack.Children.Add(actions);
        if (pill && running)
        {
            Point? start = null;
            frame.MouseLeftButtonDown += (_, e) => { start = e.GetPosition(frame); };
            frame.MouseMove += (_, e) =>
            {
                if (start is Point p && e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(frame) - p).Length > 4)
                { start = null; DragMove(); }
            };
            frame.MouseLeftButtonUp += (_, _) => { if (start.HasValue) TogglePill(); start = null; };
        }
    }
}
