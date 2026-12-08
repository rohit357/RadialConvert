using System.Diagnostics;
using System.Globalization;

namespace RadialConvert.Core.Backends;

public abstract class ProcessConverter(string? executable) : IConverter
{
    public string? Executable { get; } = executable;

    public async Task<string> ConvertAsync(string input, Conversion conversion, CancellationToken cancellation,
        IProgress<MediaProgress>? progress = null, string? outputDirectory = null)
    {
        input = Path.GetFullPath(input);
        var exe = Executable ?? throw new InvalidOperationException("Backend unavailable.");
        var directory = outputDirectory ?? Path.GetDirectoryName(input)!;
        Directory.CreateDirectory(directory);
        bool media = this is FFmpegConverter;
        using var slot = media ? await EncoderSlots.AcquireAsync(cancellation,
            () => progress?.Report(new(Queued: true))).ConfigureAwait(false) : null;
        cancellation.ThrowIfCancellationRequested();
        using var source = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
        RemoveAbandonedOutputs(directory);
        var scratch = $".radial-job-{Environment.ProcessId}-" + Guid.NewGuid().ToString("N") + "." + conversion.OutputExt;
        var temporary = Path.Combine(directory, scratch);
        // Reserve the destination before encoding so a read-only directory fails immediately.
        try { using var reservation = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
        catch (UnauthorizedAccessException ex) { throw new OutputAccessException(ex); }
        try
        {
            File.Delete(temporary);
            progress?.Report(new());
            double? duration = media ? await Probe(exe, input, directory, cancellation).ConfigureAwait(false) : null;
            using var deadline = new CancellationTokenSource(MediaProgress.TimeoutFor(duration));
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token);
            var timer = Stopwatch.StartNew();
            async Task Encode(IEnumerable<string> arguments)
            {
                if (media) arguments = new[] { "-progress", "pipe:1", "-nostats" }.Concat(arguments);
                await ToolProcess.Run(exe, directory, arguments, line =>
                {
                    if (MediaProgress.Parse(line, duration, timer.Elapsed) is { } value) progress?.Report(value);
                }, stop.Token, slot is null ? null : int.Parse(Path.GetFileName(slot.Name), CultureInfo.InvariantCulture)).ConfigureAwait(false);
            }
            try
            {
                if (conversion.TryStreamCopy)
                {
                    try { await Encode(["-nostdin","-hide_banner","-loglevel","error","-n","-i",input,
                        "-map","0:v:0?","-map","0:a:0?","-c","copy",scratch]).ConfigureAwait(false); }
                    catch (ToolFailure)
                    {
                        File.Delete(temporary);
                        timer.Restart();
                        await Encode(conversion.Arguments(input, scratch)).ConfigureAwait(false);
                    }
                }
                else await Encode(conversion.Arguments(input, scratch)).ConfigureAwait(false);
                stop.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            { throw new TimeoutException("Conversion exceeded its time limit."); }
            if (new FileInfo(temporary).Length == 0) throw new IOException("The tool produced an empty file.");
            return OutputFile.Publish(temporary, Path.Combine(directory, Path.GetFileName(input)), conversion.OutputExt);
        }
        finally { File.Delete(temporary); }
    }

    private static void RemoveAbandonedOutputs(string directory)
    {
        try
        {
            foreach (var path in Directory.EnumerateFiles(directory, ".radial-job-*-*.*"))
            {
                var parts = Path.GetFileNameWithoutExtension(path).Split('-');
                if (parts.Length != 4 || !int.TryParse(parts[2], out int id) || id <= 0 ||
                    !Guid.TryParseExact(parts[3], "N", out _)) continue;
                try { using var owner = Process.GetProcessById(id); }
                catch (ArgumentException) { File.Delete(path); }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task<double?> Probe(string exe, string input, string directory, CancellationToken token)
    {
        string probe = Path.Combine(Path.GetDirectoryName(exe)!, "ffprobe.exe");
        if (!File.Exists(probe)) return null;
        double? duration = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await ToolProcess.Run(probe, directory, ["-v","error","-show_entries","format=duration",
                "-of","default=nw=1:nk=1",input], line =>
            {
                if (double.TryParse(line, CultureInfo.InvariantCulture, out double seconds) &&
                    double.IsFinite(seconds) && seconds > 0) duration = seconds;
            }, timeout.Token).ConfigureAwait(false);
        }
        catch (ToolFailure) { }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        return duration;
    }
}

public sealed class OutputAccessException(Exception cause) : IOException("Cannot write to the destination folder.", cause);
