using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using RadialConvert.Core;

namespace RadialConvert.Services;

internal static class ShellRegistration
{
    private const string Root = @"Software\Classes\SystemFileAssociations";
    private const string Owner = "RadialConvert.RegistryVerb.v1";
    private const string Marker = "RadialConvertOwner";
    private const string Suffix = @"\shell\RadialConvert";
    private static readonly string State = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadialConvert");
    private static readonly string Log = Path.Combine(State, "installed-keys.txt");

    [DllImport("shell32.dll")] private static extern void SHChangeNotify(int id, uint flags, nint first, nint second);

    public static int Run(bool install)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            using var mutex = new Mutex(false, $@"Local\RadialConvert.Shell.{identity.User!.Value}");
            try { if (!mutex.WaitOne(0)) return 2; }
            catch (AbandonedMutexException) { /* The write-ahead log survives an interrupted update. */ }
            try
            {
                var logged = ReadLog();
                bool changed = install ? Install(logged) : Uninstall(logged);
                if (changed) SHChangeNotify(0x08000000, 0, 0, 0);
            }
            finally { mutex.ReleaseMutex(); }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string[]? ReadLog()
    {
        if (!File.Exists(Log)) return null;
        var lines = File.ReadAllLines(Log);
        string pattern = @"\AHKCU\\" + Regex.Escape(Root) + @"\\\.[a-zA-Z0-9]+" + Regex.Escape(Suffix) + @"\z";
        if (lines.Any(line => !Regex.IsMatch(line, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
            throw new InvalidDataException("Invalid RadialConvert registry log.");
        return lines.Select(line => line[5..]).ToArray();
    }

    private static bool Install(string[]? logged)
    {
        var matrix = ConversionMatrix.Load(Path.Combine(AppContext.BaseDirectory, "conversions.json"));
        var keys = matrix.InputExtensions.Select(ext => $@"{Root}\.{ext}{Suffix}").ToArray();
        if (keys.Length == 0) throw new InvalidDataException("The conversion matrix is empty.");
        foreach (var stale in (logged ?? []).Except(keys, StringComparer.OrdinalIgnoreCase))
        {
            using var existing = Registry.CurrentUser.OpenSubKey(stale);
            if (existing != null) throw new InvalidDataException("Uninstall the previous matrix before removing extensions.");
        }

        string exe = Environment.ProcessPath!;
        string command = $"\"{exe}\" \"%1\"";
        string icon = $"\"{exe}\",0";
        var changes = new List<(string Key, bool Backup)>();
        foreach (string path in keys)
        {
            using var key = Registry.CurrentUser.OpenSubKey(path);
            if (key != null && !IsOwned(key)) throw new InvalidOperationException($"Unrecognized owner at HKCU\\{path}.");
            using var sub = key?.OpenSubKey("command");
            if (key?.GetValue("") as string != "Convert..." || key.GetValue("Icon") as string != icon ||
                key.GetValue("MultiSelectModel") as string != "Single" || sub?.GetValue("") as string != command)
                changes.Add((path, key != null));
        }
        Directory.CreateDirectory(State);
        foreach (var change in changes.Where(c => c.Backup))
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"))
                { UseShellExecute = false, CreateNoWindow = true };
            info.ArgumentList.Add("export");
            info.ArgumentList.Add(@"HKCU\" + change.Key);
            info.ArgumentList.Add(Path.Combine(State, $"backup-{Guid.NewGuid():N}.reg"));
            using var process = Process.Start(info)!;
            process.WaitForExit();
            if (process.ExitCode != 0) throw new IOException("Registry backup failed.");
        }
        string pending = Path.Combine(State, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllLines(pending, keys.Select(k => @"HKCU\" + k));
            File.Move(pending, Log, true);
        }
        finally { File.Delete(pending); }
        foreach (var change in changes)
        {
            using var key = Registry.CurrentUser.CreateSubKey(change.Key);
            key.SetValue(Marker, Owner);
            key.SetValue("", "Convert...");
            key.SetValue("Icon", icon);
            key.SetValue("MultiSelectModel", "Single");
            using var sub = key.CreateSubKey("command");
            sub.SetValue("", command);
        }
        return changes.Count > 0;
    }

    private static bool IsOwned(RegistryKey key) => key.GetValue(Marker) as string == Owner;

    private static bool Uninstall(string[]? logged)
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root);
        var candidates = logged ?? (root?.GetSubKeyNames() ?? []).Where(ext => Regex.IsMatch(ext, @"\A\.[a-zA-Z0-9]+\z"))
            .Select(ext => $@"{Root}\{ext}{Suffix}").ToArray();
        bool changed = false;
        foreach (string path in candidates)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(path))
                if (key == null || !IsOwned(key)) continue;
            Registry.CurrentUser.DeleteSubKeyTree(path, false);
            changed = true;
        }
        if (File.Exists(Log)) File.Delete(Log);
        if (Directory.Exists(State) && !Directory.EnumerateFileSystemEntries(State).Any()) Directory.Delete(State);
        return changed;
    }
}
