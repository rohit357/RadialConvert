using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

namespace RadialConvert.Core;

public sealed record Conversion(string OutputExt, string Backend, string[] ArgsTemplate, bool TryStreamCopy = false)
{
    public IEnumerable<string> Arguments(string input, string output) =>
        ArgsTemplate.Select(arg => Regex.Replace(arg, @"\{(input|output)\}",
            match => match.Value == "{input}" ? input : output));
}

[JsonSerializable(typeof(Conversion[]))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal partial class MatrixJsonContext : JsonSerializerContext;

public sealed class ConversionMatrix
{
    private readonly Dictionary<string, Conversion[]> entries = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> InputExtensions => entries.Keys;

    public static ConversionMatrix Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var matrix = new ConversionMatrix();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            var items = property.Value.Deserialize(MatrixJsonContext.Default.ConversionArray);
            if (!ValidExtension(property.Name) || items is not { Length: > 0 } ||
                items.Any(c => c is null || !ValidExtension(c.OutputExt) ||
                    string.IsNullOrWhiteSpace(c.Backend) || c.ArgsTemplate is null ||
                    c.ArgsTemplate.Any(a => a is null) ||
                    !c.ArgsTemplate.Any(a => a.Contains("{input}")) ||
                    !c.ArgsTemplate.Contains("{output}")) ||
                items.DistinctBy(c => c.OutputExt, StringComparer.OrdinalIgnoreCase).Count() != items.Length ||
                !matrix.entries.TryAdd(property.Name, items))
                throw new InvalidDataException($"Invalid conversion list for '{property.Name}'.");
        }
        return matrix;
    }

    private static bool ValidExtension(string? value) =>
        value is { Length: > 0 } && value.All(char.IsAsciiLetterOrDigit);

    public IReadOnlyList<Conversion> Lookup(string extension) =>
        entries.GetValueOrDefault(extension.TrimStart('.')) ?? [];
}
