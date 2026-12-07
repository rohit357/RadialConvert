namespace RadialConvert.Core;

public static class BackendDetection
{
    public static string? Find(string executable)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
            .Select(p => p.Trim().Trim('"')).Where(Path.IsPathFullyQualified).ToList();
        folders.Add(Path.Combine(local, "Microsoft", "WinGet", "Links"));
        folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop", "shims"));
        folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "chocolatey", "bin"));
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (executable == "magick")
        {
            folders.AddRange(Directories(programFiles, "ImageMagick*"));
            folders.AddRange(Directories(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "ImageMagick*"));
        }
        else
        {
            folders.Add(Path.Combine(programFiles, "ffmpeg", "bin"));
            folders.Add(Path.Combine(Path.GetPathRoot(programFiles)!, "ffmpeg", "bin"));
        }
        foreach (var folder in folders)
        {
            var path = Path.Combine(folder, executable + ".exe");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static string[] Directories(string root, string pattern)
    {
        try { return Directory.GetDirectories(root, pattern); }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }
}
