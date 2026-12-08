using RadialConvert.Core;
using Xunit;

namespace RadialConvert.Tests;

public class ConversionTests
{
    [Fact]
    public void MatrixLoadsAliasesAndAudioExtraction()
    {
        var matrix = ConversionMatrix.Load(Path.Combine(AppContext.BaseDirectory, "conversions.json"));
        Assert.Equal(new[] { "jpg", "webp", "bmp", "tiff", "ico" },
            matrix.Lookup(".PNG").Select(c => c.OutputExt));
        Assert.All(matrix.Lookup("jpeg"), c => Assert.Equal("ImageMagick", c.Backend));
        Assert.Equal(new[] { "mkv", "webm", "mov", "avi", "mp3", "wav", "gif" },
            matrix.Lookup(".MP4").Select(c => c.OutputExt));
        Assert.Empty(matrix.Lookup("docx"));
    }

    [Fact]
    public void ShippedMatrixExcludesTheInputFormatIncludingJpegAliases()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "conversions.json");
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        var matrix = ConversionMatrix.Load(path);
        static string Format(string ext) => ext.ToLowerInvariant() is "jpeg" ? "jpg" : ext.ToLowerInvariant();
        foreach (var input in json.RootElement.EnumerateObject())
            Assert.DoesNotContain(matrix.Lookup(input.Name), item => Format(item.OutputExt) == Format(input.Name));
    }

    [Fact]
    public void ImagesUseOneCanonicalJpgOutput()
    {
        var matrix = ConversionMatrix.Load(Path.Combine(AppContext.BaseDirectory, "conversions.json"));
        foreach (var extension in new[] { "png", "bmp", "webp", "tiff", "ico" })
            Assert.Equal("jpg", Assert.Single(matrix.Lookup(extension), c => c.OutputExt is "jpeg" or "jpg").OutputExt);
    }

    [Fact]
    public void ArgumentsPreserveLiteralPathsAndTokenBoundaries()
    {
        const string input = """C:\media files\猫 "{output}".png""";
        const string output = """C:\new files\🌙 {input}.webp""";
        var c = new Conversion("webp", "ImageMagick", ["{input}[0]", "-quality", "85", "{output}"]);
        Assert.Equal(new[] { input + "[0]", "-quality", "85", output }, c.Arguments(input, output));
    }

    [Fact]
    public void RejectsUnsafeOutputExtension()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"png":[{"outputExt":"../bad","backend":"test","argsTemplate":["{input}","{output}"]}]}""");
            Assert.Throws<InvalidDataException>(() => ConversionMatrix.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ConcurrentOutputsNeverReplaceEarlierFiles()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string input = Path.Combine(folder, "猫 clip.mp4");
            string existing = Path.ChangeExtension(input, "wav");
            File.WriteAllText(existing, "original");
            var tasks = Enumerable.Range(0, 4).Select(i => Task.Run(() =>
            {
                string scratch = Path.Combine(folder, i.ToString());
                File.WriteAllText(scratch, i.ToString());
                return OutputFile.Publish(scratch, input, "wav");
            })).ToArray();
            var outputs = await Task.WhenAll(tasks);
            Assert.Equal("original", File.ReadAllText(existing));
            Assert.Equal(4, outputs.Distinct().Count());
            for (int i = 1; i <= 4; i++)
                Assert.Contains(Path.Combine(folder, $"猫 clip ({i}).wav"), outputs);
        }
        finally { Directory.Delete(folder, true); }
    }
}
