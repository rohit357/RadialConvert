namespace RadialConvert.Core.Backends;

public sealed class FFmpegConverter() : ProcessConverter(BackendDetection.Find("ffmpeg"));
