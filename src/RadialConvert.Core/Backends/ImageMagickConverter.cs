namespace RadialConvert.Core.Backends;

public sealed class ImageMagickConverter() : ProcessConverter(BackendDetection.Find("magick"));
