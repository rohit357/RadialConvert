using RadialConvert.Core;
using Xunit;

namespace RadialConvert.Tests;

public class GeometryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryDirectionSelectsOneSlicePerVisibleRing(bool expanded)
    {
        for (int count = 2; count <= 12; count++)
        {
            var slices = WheelGeometry.Layout(count, expanded).ToArray();
            Assert.Equal(Math.Min(count, 8) + (expanded && count > 8 ? count - 7 : 0), slices.Length);
            Assert.Equal(count > 8, slices.Any(s => s.Index == WheelGeometry.More));
            Assert.DoesNotContain(slices, s => s.Contains(0, 0) || s.Contains(180, 0));
            foreach (var s in slices)
            {
                var (x, y) = s.Point((s.Inner + s.Outer) / 2, s.Start + s.Sweep / 2);
                Assert.Equal(s, Assert.Single(slices, item => item.Contains(x, y)));
            }
            for (int degree = 0; degree < 360; degree++)
            {
                double angle = (degree + 0.1) * Math.PI / 180;
                Assert.Single(slices, s => s.Contains(75 * Math.Cos(angle), 75 * Math.Sin(angle)));
            }
        }
    }
}
