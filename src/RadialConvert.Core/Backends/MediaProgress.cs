using System.Globalization;

namespace RadialConvert.Core.Backends;

public sealed record MediaProgress(double? Percent = null, TimeSpan? Eta = null, bool Queued = false)
{
    public static TimeSpan TimeoutFor(double? seconds) =>
        TimeSpan.FromSeconds(Math.Clamp((seconds ?? 420) * 4 + 120, 180, 86400));

    public static MediaProgress? Parse(string line, double? duration, TimeSpan elapsed)
    {
        const string prefix = "out_time_us=";
        if (!line.StartsWith(prefix, StringComparison.Ordinal) || duration is not > 0 ||
            !long.TryParse(line.AsSpan(prefix.Length), CultureInfo.InvariantCulture, out long microseconds)) return null;
        double fraction = Math.Clamp(microseconds / 1e6 / duration.Value, 0, 1);
        return new(fraction * 100, fraction <= 0 ? null :
            TimeSpan.FromSeconds(Math.Min(86400 * 30, elapsed.TotalSeconds * (1 - fraction) / fraction)));
    }
}
