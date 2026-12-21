using System.Globalization;
using System.Xml.Linq;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Horizontal bars must support the same axis and label options as vertical columns.</summary>
public class BarChartTests
{
    private static ChartBuilder Chart() =>
        ChartBuilder.Create().Size(700, 420).AsStatic().HideLegend().HideCredits();

    private static SvgGeometry Render(ChartBuilder chart)
    {
        string svg = chart.RenderToSvg();
        SvgAssert.WellFormed(svg);
        return SvgGeometry.Parse(svg);
    }

    // ── Data labels ──────────────────────────────────────────────────────────

    [Fact]
    public void Bar_ShowDataLabels_LabelsEveryBar()
    {
        var g = Render(Chart().ShowDataLabels().XAxis("", "A", "B").YAxis("", 0, 100)
            .Series(s => s.AddBar("B", new double[] { 42, 17 })));

        var labels = g.Texts("data-label").ToList();
        Assert.Equal(new[] { "42", "17" }, labels.Select(t => t.Value));
        for (int i = 0; i < 2; i++)
        {
            Assert.InRange(Num(labels[i], "y"), g.Rects[i].Y, g.Rects[i].Bottom);
            Assert.True(Num(labels[i], "x") > g.Rects[i].Right, "The label belongs just past the end of its bar.");
        }
    }

    [Fact]
    public void Bar_DataLabelOnFullWidthBar_StaysInsidePlot()
    {
        var g = Render(Chart().ShowDataLabels().XAxis("", "A").YAxis("", 0, 100)
            .Series(s => s.AddBar("B", new double[] { 100 })));

        Assert.True(Num(g.Texts("data-label").Single(), "x") < g.Plot.Right);
    }

    [Fact]
    public void Bar_NegativeDataLabel_SitsLeftOfTheBar()
    {
        var g = Render(Chart().ShowDataLabels().XAxis("", "A").YAxis("", -100, 100)
            .Series(s => s.AddBar("B", new double[] { -40 })));

        Assert.True(Num(g.Texts("data-label").Single(), "x") < g.Rects[0].X);
    }

    // ── Axis drawn once, behind the bars ─────────────────────────────────────

    [Fact]
    public void Bar_MultipleSeries_DrawAxesOnce()
    {
        var g = Render(Chart().XAxis("", "North").Series(s => s
            .AddBar("One", new double[] { 10 })
            .AddBar("Two", new double[] { 20 })
            .AddBar("Three", new double[] { 30 })));

        Assert.Single(g.Texts("axis-label"), t => t.Value == "North");
        Assert.Equal(g.BottomTicks.Count, g.Lines("grid-line").Count());
        Assert.Equal(g.BottomTicks.Count, g.BottomTicks.Select(t => t.Value).Distinct().Count());
    }

    [Fact]
    public void Bar_MultipleSeries_GridIsBehindEveryBar()
    {
        string svg = Chart().XAxis("", "North").Series(s => s
            .AddBar("One", new double[] { 10 })
            .AddBar("Two", new double[] { 20 })).RenderToSvg();

        var all = XDocument.Parse(svg).Descendants().ToList();
        int lastGrid = all.FindLastIndex(e => (string?)e.Attribute("class") == "grid-line");
        int firstBar = all.FindIndex(e => e.Attribute("clip-path") != null);
        Assert.True(lastGrid < firstBar, "Grid lines must not be drawn over the bars.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bar_Interactive_AxesAreOutsideTheSeriesGroups(bool stacked)
    {
        // The legend hides a series by hiding its group; the axis must not disappear with it.
        var chart = Chart().AsInteractive().XAxis("", "North");
        if (stacked) chart.StackNormal();
        string svg = chart.Series(s => s
            .AddBar("One", new double[] { 10 })
            .AddBar("Two", new double[] { 20 })).RenderToSvg();

        var groups = XDocument.Parse(svg).Descendants().Where(e => (string?)e.Attribute("class") == "tf-sg").ToList();
        Assert.Equal(2, groups.Count);
        Assert.DoesNotContain(groups.Descendants(), e => (string?)e.Attribute("class") is "axis-label" or "axis-line" or "grid-line");
    }

    // ── Axis options ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bar_HonoursTickInterval(bool stacked)
    {
        var chart = Chart().YAxis("", 0, 100).YAxisTickInterval(25).XAxis("", "A");
        if (stacked) chart.StackNormal();
        var g = Render(chart.Series(s => s.AddBar("B", new double[] { 80 })));

        Assert.Equal(new double[] { 0, 25, 50, 75, 100 }, g.BottomTicks.Select(t => t.Value));
    }

    [Fact]
    public void Bar_LogAxis_MatchesAxis()
    {
        var g = Render(Chart().YAxisLogarithmic().XAxis("", "A", "B", "C")
            .Series(s => s.AddBar("B", new double[] { 1, 100, 10_000 })));

        Assert.Equal(new double[] { 1, 10, 100, 1000, 10_000 }, g.BottomTicks.Select(t => t.Value));
        SamePixel(Project(g.BottomTicks, 100, log: true), g.Rects[1].Right, "100");
        SamePixel(Project(g.BottomTicks, 10_000, log: true), g.Rects[2].Right, "10k");
    }

    [Fact]
    public void Bar_InvertedAxis_RunsRightToLeft()
    {
        var g = Render(Chart().YAxisInverted().YAxis("", 0, 100).XAxis("", "A")
            .Series(s => s.AddBar("B", new double[] { 30 })));

        SamePixel(g.Plot.Right, g.Rects[0].Right, "starts at 0 (right edge)");
        SamePixel(g.X(30), g.Rects[0].X, "30");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bar_UsesDisplayCultureForTicks(bool stacked)
    {
        var chart = Chart().YAxis("", 0, 5).YAxisTickInterval(2.5).XAxis("", "A")
            .Culture(CultureInfo.GetCultureInfo("de-DE"));
        if (stacked) chart.StackNormal();
        string svg = chart.Series(s => s.AddBar("B", new double[] { 5 })).RenderToSvg();

        Assert.Contains(">2,5<", svg);
        Assert.DoesNotContain(">2.5<", svg);
    }

    [Fact]
    public void Bar_HiddenValueAxis_DrawsNoTicks()
    {
        var g = Render(Chart().YAxis(y => y.Visible = false).XAxis("", "North")
            .Series(s => s.AddBar("B", new double[] { 5 })));

        Assert.Empty(g.BottomTicks);
        Assert.Contains(g.Texts("axis-label"), t => t.Value == "North");
    }

    // ── Hidden series ────────────────────────────────────────────────────────

    [Fact]
    public void Bar_HiddenSeries_TakesNoSlot()
    {
        var alone = Render(Chart().XAxis("", "A").YAxis("", 0, 50).Series(s => s.AddBar("One", new double[] { 10 })));
        var withHidden = Render(Chart().XAxis("", "A").YAxis("", 0, 50).Series(s => s
            .AddBar("Hidden", new double[] { 20 }, c => c.Hide())
            .AddBar("One", new double[] { 10 })));

        Assert.Equal(alone.Rects.Single(), withHidden.Rects.Single());
    }

    [Fact]
    public void Column_HiddenSeries_TakesNoSlot()
    {
        var alone = Render(Chart().XAxis("", "A").YAxis("", 0, 50).Series(s => s.AddColumn("One", new double[] { 10 })));
        var withHidden = Render(Chart().XAxis("", "A").YAxis("", 0, 50).Series(s => s
            .AddColumn("Hidden", new double[] { 20 }, c => c.Hide())
            .AddColumn("One", new double[] { 10 })));

        Assert.Equal(alone.Rects.Single(), withHidden.Rects.Single());
    }

    [Fact]
    public void HiddenSeries_DoesNotStretchTheAxis()
    {
        var g = Render(Chart().XAxis("", "A").Series(s => s
            .AddColumn("Hidden", new double[] { 5000 }, c => c.Hide())
            .AddColumn("One", new double[] { 10 })));

        Assert.True(g.LeftTicks.Max(t => t.Value) <= 20, "The axis should fit the visible series.");
    }

    // ── Stacked bars: titles, legend, reference lines ────────────────────────

    [Fact]
    public void StackedBar_ShowsAxisTitles()
    {
        var g = Render(Chart().StackNormal().YAxis("Revenue").XAxis("Region", "A")
            .Series(s => s.AddBar("B", new double[] { 5 })));

        Assert.Equal(new[] { "Region", "Revenue" }, g.Texts("axis-title").Select(t => t.Value).OrderBy(t => t));
    }

    [Fact]
    public void StackedBar_ValueAxisTitle_IsAboveTheLegend()
    {
        var g = Render(ChartBuilder.Create().Size(700, 420).AsStatic().HideCredits()
            .StackNormal().YAxis("Revenue").XAxis("", "A")
            .Series(s => s.AddBar("One", new double[] { 5 }).AddBar("Two", new double[] { 5 })));

        double title = Num(g.Texts("axis-title").Single(), "y");
        double legend = g.Texts("legend-label").Min(t => Num(t, "y"));
        Assert.True(title < legend - 8, $"Title baseline {title} runs into the legend at {legend}.");
    }

    [Fact]
    public void StackedBar_DrawsPlotLineAtItsValue()
    {
        var g = Render(Chart().StackNormal().YAxis("", 0, 100).XAxis("", "A")
            .YAxis(y => y.PlotLines.Add(new PlotLine { Value = 60, Color = "#123456" }))
            .Series(s => s.AddBar("B", new double[] { 60 })));

        var line = g.Elements("line").SingleOrDefault(l => (string?)l.Attribute("stroke") == "#123456");
        Assert.NotNull(line);
        SamePixel(g.X(60), Num(line!, "x1"), "plot line at 60");
    }

    [Fact]
    public void StackedBar_Percent_LabelsTicksWithPercentSign()
    {
        var g = Render(Chart().StackPercent().XAxis("", "A").Series(s => s
            .AddBar("One", new double[] { 5 }).AddBar("Two", new double[] { 5 })));

        Assert.Contains(g.Texts("axis-label"), t => t.Value == "100%");
    }
}
