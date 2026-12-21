using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Tick generation must honour the requested interval and always stay bounded.</summary>
public class AxisTickTests
{
    private const int MaxTicks = 1100;

    private static ChartBuilder Chart() =>
        ChartBuilder.Create().Size(700, 420).AsStatic().HideLegend().HideCredits();

    private static SvgGeometry Render(ChartBuilder chart) => SvgGeometry.Parse(chart.RenderToSvg());

    [Fact]
    public void SecondaryAxis_HonoursTickInterval()
    {
        var g = Render(Chart().XAxis("", "A")
            .YAxis2(y => { y.Min = 0; y.Max = 100; y.TickInterval = 50; })
            .Series(s => s
                .AddColumn("L", new double[] { 5 })
                .AddLine("R", new double[] { 80 }, c => c.OnSecondaryAxis())));

        Assert.Equal(new double[] { 0, 50, 100 }, g.RightTicks.Select(t => t.Value));
    }

    // ── Labels state the value the tick is drawn at ──────────────────────────

    private static string[] LeftLabels(ChartBuilder chart) =>
        SvgGeometry.Parse(chart.RenderToSvg()).Texts("axis-label")
            .Where(t => (string?)t.Attribute("text-anchor") == "end").Select(t => t.Value).ToArray();

    [Theory]
    [InlineData(1000, 1200, new[] { "1k", "1.05k", "1.1k", "1.15k", "1.2k" })]
    [InlineData(1_000_000, 1_020_000, new[] { "1M", "1.005M", "1.01M", "1.015M", "1.02M" })]
    [InlineData(0, 0.004, new[] { "0", "0.001", "0.002", "0.003", "0.004" })]
    [InlineData(-0.6, 0.6, new[] { "-0.6", "-0.4", "-0.2", "0", "0.2", "0.4", "0.6" })]
    [InlineData(0, 5000, new[] { "0", "1k", "2k", "3k", "4k", "5k" })]
    public void YAxis_TickLabels_AreExactAndDistinct(double min, double max, string[] expected)
    {
        Assert.Equal(expected, LeftLabels(Chart().YAxis("", min, max)
            .Series(s => s.AddLine("L", new[] { min, max }))));
    }

    [Fact]
    public void YAxis_TickLabelTemplate_IsExact()
    {
        Assert.Equal(new[] { "$1k", "$1.05k", "$1.1k", "$1.15k", "$1.2k" },
            LeftLabels(Chart().YAxis("", 1000, 1200).YAxisFormat("${value}")
                .Series(s => s.AddLine("L", new double[] { 1000, 1200 }))));
    }

    [Fact]
    public void YAxis_VerySmallTicks_AreNotLabelledZero()
    {
        var labels = LeftLabels(Chart().YAxis("", 0, 1e-8).Series(s => s.AddLine("L", new[] { 0, 1e-8 })));
        Assert.Equal(labels.Length, labels.Distinct().Count());
    }

    // Without a bound, each of these generates ticks until the process runs out of memory.

    [Fact]
    public void YAxis_IntervalFarTooSmallForRange_IsBounded()
    {
        var g = Render(Chart().YAxis("", 0, 1e6).YAxisTickInterval(0.001)
            .Series(s => s.AddLine("L", new double[] { 1, 2 })));
        Assert.InRange(g.LeftTicks.Count, 2, MaxTicks);
    }

    [Fact]
    public void YAxis_StepBelowDoublePrecision_IsBounded()
    {
        // 1e16 + 0.5 == 1e16, so adding the step never reaches the maximum.
        string svg = Chart().YAxis("", 1e16, 1e16 + 2)
            .Series(s => s.AddLine("L", new double[] { 1e16, 1e16 + 2 })).RenderToSvg();
        SvgAssert.WellFormed(svg);
    }

    [Fact]
    public void XAxis_IntervalFarTooSmallForRange_IsBounded()
    {
        var g = Render(Chart().XAxis(x => { x.Min = 0; x.Max = 1e6; x.TickInterval = 0.001; })
            .Series(s => s.AddLine("L", new double[] { 1, 2 })));
        Assert.InRange(g.BottomTicks.Count, 2, MaxTicks);
    }

    [Fact]
    public void SecondaryAxis_IntervalFarTooSmallForRange_IsBounded()
    {
        var g = Render(Chart()
            .YAxis2(y => { y.Min = 0; y.Max = 1e6; y.TickInterval = 0.001; })
            .Series(s => s.AddLine("R", new double[] { 1, 2 }, c => c.OnSecondaryAxis())));
        Assert.InRange(g.RightTicks.Count, 2, MaxTicks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BarAxis_IntervalFarTooSmallForRange_IsBounded(bool stacked)
    {
        var chart = Chart().YAxis("", 0, 1e6).YAxisTickInterval(0.001).XAxis("", "A");
        if (stacked) chart.StackNormal();
        var g = Render(chart.Series(s => s.AddBar("B", new double[] { 5 })));
        Assert.InRange(g.BottomTicks.Count, 2, MaxTicks);
    }

    [Fact]
    public void YAxis_ManyButReasonableTicks_AreKept()
    {
        var g = Render(Chart().YAxis("", 0, 200).YAxisTickInterval(1)
            .Series(s => s.AddLine("L", new double[] { 1, 2 })));
        Assert.Equal(201, g.LeftTicks.Count);
    }
}
