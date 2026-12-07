using System.Diagnostics;
using System.Text;

namespace RadialConvert.Core.Backends;

public abstract class ProcessConverter(string? executable) : IConverter
{
    public string? Executable { get; } = executable;

    public async Task<string> ConvertAsync(string input, Conversion conversion, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        input = Path.GetFullPath(input);
        var info = new ProcessStartInfo(Executable ?? throw new InvalidOperationException("Backend unavailable."))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(input)!
        };
        // Relative, generated output names keep backend filename patterns out of the destination path.
        string scratch = ".radial-" + Guid.NewGuid().ToString("N") + "." + conversion.OutputExt;
        string temporary = Path.Combine(info.WorkingDirectory, scratch);
        foreach (var argument in conversion.Arguments(input, scratch)) info.ArgumentList.Add(argument);

        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(30));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token);
        using var process = new Process { StartInfo = info };
        try
        {
            process.Start();
            var diagnostic = ReadTail(process.StandardError);
            try { await process.WaitForExitAsync(stop.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().ConfigureAwait(false);
                await diagnostic.ConfigureAwait(false);
                if (!cancellation.IsCancellationRequested) throw new TimeoutException("Conversion exceeded 30 minutes.");
                throw;
            }
            string detail = await diagnostic.ConfigureAwait(false);
            if (process.ExitCode != 0)
                throw new InvalidOperationException(detail.Length == 0 ? $"Backend exited with code {process.ExitCode}." : detail);
            if (new FileInfo(temporary).Length == 0) throw new IOException("Backend produced an empty file.");
            stop.Token.ThrowIfCancellationRequested();
            return OutputFile.Publish(temporary, input, conversion.OutputExt);
        }
        finally { File.Delete(temporary); }
    }

    private static async Task<string> ReadTail(StreamReader reader)
    {
        var tail = new StringBuilder();
        var buffer = new char[2048];
        int read;
        while ((read = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            tail.Append(buffer, 0, read);
            if (tail.Length > 4096) tail.Remove(0, tail.Length - 4096);
        }
        return tail.ToString().Trim();
    }
}
