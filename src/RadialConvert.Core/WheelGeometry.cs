namespace RadialConvert.Core;

public readonly record struct Slice(double Inner, double Outer, double Start, double Sweep, int Index)
{
    public (double X, double Y) Point(double radius, double angle) =>
        (radius * Math.Cos(angle), radius * Math.Sin(angle));

    public bool Contains(double x, double y)
    {
        double radius = Math.Sqrt(x * x + y * y);
        double angle = (Math.Atan2(y, x) - Start) % Math.Tau;
        if (angle < 0) angle += Math.Tau;
        return radius >= Inner && radius < Outer && angle < Sweep;
    }
}

public static class WheelGeometry
{
    public const double Center = 45, Primary = 112, Outer = 165;
    public const int More = -1;

    public static IEnumerable<Slice> Layout(int count, bool expanded)
    {
        int primary = Math.Min(count, 8);
        for (int i = 0; i < primary; i++)
            yield return Sector(i, primary, Center, Primary, count > 8 && i == 7 ? More : i);
        if (expanded && count > 8)
            for (int i = 7; i < count; i++)
                yield return Sector(i - 7, count - 7, Primary, Outer, i);
    }

    private static Slice Sector(int i, int count, double inner, double outer, int index)
    {
        double sweep = Math.Tau / count;
        return new(inner, outer, -Math.PI / 2 + (i - 0.5) * sweep, sweep, index);
    }
}
