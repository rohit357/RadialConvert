using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace RadialConvert.Core.Backends;

internal static class ToolProcess
{
    public static async Task Run(string exe, string directory, IEnumerable<string> args, Action<string>? stdout,
        CancellationToken token, int? slot = null)
    {
        var info = new ProcessStartInfo(exe) { WorkingDirectory = directory, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        token.ThrowIfCancellationRequested();
        string command = string.Join(" ", new[] { exe }.Concat(info.ArgumentList).Select(Quote));
        Trace.WriteLine(command, "RadialConvert.Tool");
        using var process = Process.Start(info) ?? throw new IOException("Could not start the conversion tool.");
        void Kill()
        {
            try { if (!process.HasExited) process.Kill(true); }
            catch (InvalidOperationException) { }
            catch (Win32Exception) when (process.HasExited) { }
        }
        EventHandler exit = (_, _) => Kill();
        AppDomain.CurrentDomain.ProcessExit += exit;
        try
        {
            using var registration = token.Register(Kill);
            ChildLifetime.Attach(process);
            if (slot.HasValue)
            {
                try
                {
                    process.PriorityClass = ProcessPriorityClass.BelowNormal;
                    if (OperatingSystem.IsWindows())
                    {
                        long allowed = (long)process.ProcessorAffinity;
                        long half = allowed & (slot == 0 ? 0x5555555555555555L : unchecked((long)0xAAAAAAAAAAAAAAAAUL));
                        if (half != 0) process.ProcessorAffinity = (nint)half;
                    }
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { }
            }
            var errors = ReadTail(process.StandardError);
            var output = Drain(process.StandardOutput, stdout);
            await Task.WhenAll(process.WaitForExitAsync(), errors, output).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0)
            {
                // Serialize arguments with ProcessStartInfo's Windows quoting rules in diagnostics.
                throw new ToolFailure($"{command}\n{await errors.ConfigureAwait(false)}");
            }
        }
        finally { AppDomain.CurrentDomain.ProcessExit -= exit; }
    }

    private static string Quote(string arg) => arg.Length > 0 && !arg.Any(c => char.IsWhiteSpace(c) || c == '"')
        ? arg : "\"" + System.Text.RegularExpressions.Regex.Replace(arg, "(\\\\*)\"|(\\\\+)$",
            m => m.Value.EndsWith('"') ? new string('\\', 2 * (m.Length - 1) + 1) + "\"" : m.Value + m.Value) + "\"";

    private static async Task Drain(StreamReader reader, Action<string>? accept)
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is string line) accept?.Invoke(line);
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

public sealed class ToolFailure(string message) : IOException(message);
