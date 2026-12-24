using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Automatic value-axis ranges that fit the data instead of including zero.</summary>
public class StartAtZeroTests
{
    private static ChartBuilder Chart() =>
        ChartBuilder.Create().Size(700, 420).AsStatic().HideLegend().HideCredits().YAxisStartAtZero(false);

    private static SvgGeometry Render(ChartBuilder chart)
    {
        string svg = chart.RenderToSvg();
        SvgAssert.WellFormed(svg);
        return SvgGeometry.Parse(svg);
    }

    /// <summary>Asserts which values the tick labels put at the bottom and the top edge of the plot.</summary>
    private static void AssertRange(double bottom, double top, SvgGeometry g, List<Tick>? ticks = null)
    {
        SamePixel(g.Plot.Bottom, Project(ticks ?? g.LeftTicks, bottom), $"{bottom} at the bottom");
        SamePixel(g.Plot.Y, Project(ticks ?? g.LeftTicks, top), $"{top} at the top");
    }

    private static readonly double[] Price = { 183, 191, 187, 199 };

    [Fact]
    public void Default_IncludesZero() =>
        AssertRange(0, 199, Render(Chart().YAxisStartAtZero().Series(s => s.AddLine("P", Price))));

    [Fact]
    public void Line_UsesTheWholeHeight()
    {
        var g = Render(Chart().Series(s => s.AddLine("P", Price)));

        AssertRange(180, 200, g);
        var line = g.Paths.Single();
        for (int i = 0; i < Price.Length; i++) SamePixel(g.Y(Price[i]), line[i].Y, $"point {i}");
    }

    [Theory]
    [InlineData(new[] { 183.0, 199 }, 180, 200)]
    [InlineData(new[] { -199.0, -183 }, -200, -180)]
    [InlineData(new[] { -5.0, 10 }, -6, 10)]
    [InlineData(new[] { 0.42, 0.58 }, 0.42, 0.58)]
    [InlineData(new[] { 1_000_100.0, 1_000_900 }, 1_000_000, 1_001_000)]
    [InlineData(new[] { 0.3, 0.8 }, 0.3, 0.8)]
    public void Range_EndsOnTheTicksAroundTheData(double[] data, double bottom, double top)
    {
        var g = Render(Chart().Series(s => s.AddLine("P", data)));

        AssertRange(bottom, top, g);
        Assert.Contains(g.LeftTicks, t => Math.Abs(t.Value - bottom) < 1e-6);
        Assert.Contains(g.LeftTicks, t => Math.Abs(t.Value - top) < 1e-6);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(250_000)]
    public void EqualValues_SitInsideThePlot(double value)
    {
        var g = Render(Chart().Series(s => s.AddLine("P", new[] { value, value })));

        Assert.InRange(g.Paths.Single()[0].Y, g.Plot.Y + 20, g.Plot.Bottom - 20);
    }

    [Fact]
    public void ExplicitEnds_Win()
    {
        AssertRange(150, 200, Render(Chart().YAxis("", min: 150).Series(s => s.AddLine("P", Price))));
        AssertRange(180, 230, Render(Chart().YAxis("", max: 230).YAxisTickInterval(10).Series(s => s.AddLine("P", Price))));
    }

    [Fact]
    public void TickInterval_SetsTheRounding() =>
        AssertRange(175, 200, Render(Chart().YAxisTickInterval(25).Series(s => s.AddLine("P", Price))));

    [Fact]
    public void Inverted_StillFits() =>
        AssertRange(200, 180, Render(Chart().YAxisInverted().Series(s => s.AddLine("P", Price))));

    [Fact]
    public void Columns_RestOnTheAxis()
    {
        var g = Render(Chart().Series(s => s.AddColumn("P", Price)));

        AssertRange(180, 200, g);
        Assert.All(g.Rects, r => SamePixel(g.Plot.Bottom, r.Bottom, "column base"));
        SamePixel(g.Y(183), g.Rects[0].Y, "column top");
    }

    [Theory]
    [InlineData(new[] { 180.0, 190, 200 })]
    [InlineData(new[] { -180.0, -190, -200 })]
    public void ShortestColumnAndBar_AreStillVisible(double[] data)
    {
        var columns = Render(Chart().Series(s => s.AddColumn("P", data)));
        var bars = Render(Chart().XAxis("", "A", "B", "C").Series(s => s.AddBar("P", data)));

        Assert.All(columns.Rects, r => Assert.True(r.Height > 10, $"{r}"));
        Assert.All(bars.Rects, r => Assert.True(r.Width > 10, $"{r}"));
    }

    [Fact]
    public void HorizontalBars_Fit()
    {
        var g = Render(Chart().XAxis("", "A", "B", "C", "D").Series(s => s.AddBar("P", Price)));

        Assert.Equal(180, g.BottomTicks.Min(t => t.Value));
        SamePixel(g.X(191), g.Rects[1].Right, "bar end");
    }

    [Fact]
    public void Candlestick_Fits()
    {
        var g = Render(Chart().Series(s => s.AddCandlestick("P", new[] { new OhlcPoint(185, 193, 183, 190), new OhlcPoint(190, 199, 188, 195) })));

        AssertRange(180, 200, g);
    }

    [Fact]
    public void SecondaryAxis_FitsOnItsOwn()
    {
        var g = Render(Chart().YAxisStartAtZero().YAxis2StartAtZero(false).Series(s => s
            .AddColumn("Sales", new double[] { 10, 20, 30, 40 })
            .AddLine("P", Price, c => c.OnSecondaryAxis())));

        AssertRange(0, 40, g);
        AssertRange(180, 200, g, g.RightTicks);
    }

    [Fact]
    public void StackedColumns_KeepZero()
    {
        var g = Render(Chart().StackNormal().Series(s => s.AddColumn("A", Price).AddColumn("B", Price)));

        SamePixel(g.Plot.Bottom, g.Y(0), "zero");
    }

    [Fact]
    public void Waterfall_KeepsZero()
    {
        var g = Render(Chart().Series(s => s.AddWaterfall("W", new double[] { 183, 10, -5, 0 })));
        SamePixel(g.Plot.Bottom, g.Y(0), "zero");
    }

    [Fact]
    public void LogAxis_IsUnaffected()
    {
        var data = new double[] { 12, 95, 800 };
        string Svg(bool zero) => ChartBuilder.Create().Id("c").AsStatic().YAxisLogarithmic().YAxisStartAtZero(zero)
            .Series(s => s.AddLine("L", data)).RenderToSvg();

        Assert.Equal(Svg(true), Svg(false));
    }

    [Fact]
    public void NothingToFit_StillRenders() =>
        Render(Chart().Series(s => s.AddLine("P", new double?[] { null, null })));
}
