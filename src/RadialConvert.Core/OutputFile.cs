namespace RadialConvert.Core;

public static class OutputFile
{
    public static string Publish(string temporary, string input, string extension)
    {
        string directory = Path.GetDirectoryName(input)!;
        string stem = Path.GetFileNameWithoutExtension(input);
        for (int i = 0; ; i++)
        {
            string suffix = i == 0 ? "" : $" ({i})";
            string target = Path.Combine(directory, $"{stem}{suffix}.{extension}");
            try
            {
                File.Move(temporary, target, overwrite: false);
                return target;
            }
            catch (IOException) when (File.Exists(target) || Directory.Exists(target)) { }
        }
    }
}
