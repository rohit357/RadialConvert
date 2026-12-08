namespace RadialConvert.Core.Backends;

public interface IConverter
{
    string? Executable { get; }
    Task<string> ConvertAsync(string input, Conversion conversion, CancellationToken cancellation,
        IProgress<MediaProgress>? progress = null, string? outputDirectory = null);
}
