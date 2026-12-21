using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>
/// Every mark must be drawn on the same scale as the axis labels beside it. Each test projects a data
/// value through the rendered tick labels and compares the result with where the mark was drawn.
/// </summary>
public class AxisScaleTests
{
    private static ChartBuilder Chart(int width = 700, int height = 420) =>
        ChartBuilder.Create().Size(width, height).AsStatic().HideLegend().HideCredits();

    private static SvgGeometry Render(ChartBuilder chart)
    {
        string svg = chart.RenderToSvg();
        SvgAssert.WellFormed(svg);
        return SvgGeometry.Parse(svg);
    }

    private static void AssertInsidePlot(SvgGeometry g)
    {
        foreach (var r in g.Rects)
            Assert.True(r.Y >= g.Plot.Y - 0.5 && r.Bottom <= g.Plot.Bottom + 0.5 && r.X >= g.Plot.X - 0.5 && r.Right <= g.Plot.Right + 0.5,
                $"{r} is outside the plot {g.Plot}.");
    }

    private static readonly string[] Two = { "A", "B" };

    // ── Bubble ───────────────────────────────────────────────────────────────

    [Fact]
    public void Bubble_YPositions_MatchAxisTicks()
    {
        var g = Render(Chart().Series(s => s.AddBubble("B", new[]
        {
            new BubblePoint(1, 100, 5), new BubblePoint(2, 150, 5), new BubblePoint(3, 200, 5)
        })));

        Assert.Equal(3, g.Circles.Count);
        SamePixel(g.Y(100), g.Circles[0].Cy, "Y=100");
        SamePixel(g.Y(150), g.Circles[1].Cy, "Y=150");
        SamePixel(g.Y(200), g.Circles[2].Cy, "Y=200");
    }

    [Fact]
    public void Bubble_XPositions_MatchAxisTicks()
    {
        var g = Render(Chart().XAxisTickInterval(1).Series(s => s.AddBubble("B", new[]
        {
            new BubblePoint(1, 10, 5), new BubblePoint(2, 20, 5), new BubblePoint(3, 30, 5)
        })));

        SamePixel(g.X(1), g.Circles[0].Cx, "X=1");
        SamePixel(g.X(2), g.Circles[1].Cx, "X=2");
        SamePixel(g.X(3), g.Circles[2].Cx, "X=3");
    }

    [Fact]
    public void Bubble_XTickLabels_CoverTheData()
    {
        var g = Render(Chart().XAxisTickInterval(50).Series(s => s.AddBubble("B", new[]
        {
            new BubblePoint(1000, 10, 5), new BubblePoint(1200, 20, 5)
        })));

        Assert.Contains(g.BottomTicks, t => t.Value == 1000);
        Assert.Contains(g.BottomTicks, t => t.Value == 1200);
        SamePixel(g.X(1000), g.Circles[0].Cx, "X=1000");
        SamePixel(g.X(1200), g.Circles[1].Cx, "X=1200");
    }

    [Fact]
    public void Bubble_MultipleSeries_ShareOneScale()
    {
        var g = Render(Chart().XAxisTickInterval(200).Series(s => s
            .AddBubble("Small", new[] { new BubblePoint(10, 10, 5) })
            .AddBubble("Large", new[] { new BubblePoint(1000, 1000, 5) })));

        SamePixel(g.X(10), g.Circles[0].Cx, "small X");
        SamePixel(g.Y(10), g.Circles[0].Cy, "small Y");
        SamePixel(g.X(1000), g.Circles[1].Cx, "large X");
        SamePixel(g.Y(1000), g.Circles[1].Cy, "large Y");
    }

    [Fact]
    public void Bubble_MultipleSeries_ShareOneSizeScale()
    {
        var g = Render(Chart().Series(s => s
            .AddBubble("Small", new[] { new BubblePoint(1, 1, 10) })
            .AddBubble("Large", new[] { new BubblePoint(2, 2, 1000) })));

        Assert.True(g.Circles[0].R < g.Circles[1].R / 2,
            $"Z=10 has radius {g.Circles[0].R} next to Z=1000 with radius {g.Circles[1].R}.");
    }

    [Fact]
    public void Bubble_InvertedYAxis_MatchesAxisTicks()
    {
        var g = Render(Chart().YAxisInverted().Series(s => s.AddBubble("B", new[]
        {
            new BubblePoint(1, 100, 5), new BubblePoint(2, 200, 5)
        })));

        Assert.True(g.Circles[0].Cy < g.Circles[1].Cy, "On an inverted axis the smaller value is higher up.");
        SamePixel(g.Y(100), g.Circles[0].Cy, "Y=100");
        SamePixel(g.Y(200), g.Circles[1].Cy, "Y=200");
    }

    [Fact]
    public void Bubble_LogYAxis_MatchesAxisTicks()
    {
        var g = Render(Chart().YAxisLogarithmic().Series(s => s.AddBubble("B", new[]
        {
            new BubblePoint(1, 1, 5), new BubblePoint(2, 100, 5), new BubblePoint(3, 10_000, 5)
        })));

        SamePixel(g.Y(1, log: true), g.Circles[0].Cy, "Y=1");
        SamePixel(g.Y(100, log: true), g.Circles[1].Cy, "Y=100");
        SamePixel(g.Y(10_000, log: true), g.Circles[2].Cy, "Y=10k");
    }

    [Fact]
    public void Bubble_OnSecondaryAxis_MatchesRightTicks()
    {
        var g = Render(Chart()
            .YAxis2(y => { y.Min = 0; y.Max = 1000; })
            .Series(s => s
                .AddBubble("Left", new[] { new BubblePoint(1, 10, 5) })
                .AddBubble("Right", new[] { new BubblePoint(2, 500, 5) }, c => c.OnSecondaryAxis())));

        SamePixel(g.YRight(500), g.Circles[1].Cy, "Y2=500");
    }

    [Fact]
    public void Bubble_WithCategories_SitsOverItsCategoryLabel()
    {
        var g = Render(Chart().XAxis("", "Q1", "Q2", "Q3").Series(s => s.AddBubble("B", new[]
        {
            new BubblePoint(0, 1, 5), new BubblePoint(1, 2, 5), new BubblePoint(2, 3, 5)
        })));

        var labels = g.Texts("axis-label").Where(t => t.Value.StartsWith('Q')).ToList();
        for (int i = 0; i < 3; i++)
            SamePixel(Num(labels[i], "x"), g.Circles[i].Cx, $"bubble {i}");
    }

    [Fact]
    public void Bubble_AnnotationAtSamePoint_IsConcentric()
    {
        var g = Render(Chart()
            .Series(s => s.AddBubble("B", new[]
            {
                new BubblePoint(100, 100, 5), new BubblePoint(200, 150, 5), new BubblePoint(300, 200, 5)
            }))
            .Annotations(a => a.Circle(200, 150, 20)));

        SamePixel(g.Circles[1].Cx, g.Circles[3].Cx, "annotation X");
        SamePixel(g.Circles[1].Cy, g.Circles[3].Cy, "annotation Y");
    }

    [Fact]
    public void Bubble_XPlotLine_PassesThroughMatchingPoint()
    {
        var g = Render(Chart()
            .XAxis(x => x.PlotLines.Add(new PlotLine { Value = 200, Color = "#123456" }))
            .Series(s => s.AddBubble("B", new[]
            {
                new BubblePoint(100, 1, 5), new BubblePoint(200, 2, 5), new BubblePoint(300, 3, 5)
            })));

        var line = g.Elements("line").Single(l => (string?)l.Attribute("stroke") == "#123456");
        SamePixel(g.Circles[1].Cx, Num(line, "x1"), "plot line at X=200");
    }

    [Fact]
    public void Line_NumericXTicks_WithoutExplicitRange_MatchPointIndices()
    {
        // Points sit at indices 0..4 across the full plot width, so the ticks must cover 0..4 too.
        var g = Render(Chart().XAxisTickInterval(1).Series(s => s.AddLine("L", new double[] { 1, 2, 3, 4, 5 })));

        Assert.Equal(new double[] { 0, 1, 2, 3, 4 }, g.BottomTicks.Select(t => t.Value));
        SamePixel(g.Plot.X, g.X(0), "first index");
        SamePixel(g.Plot.Right, g.X(4), "last index");
    }

    // ── Stacked columns ──────────────────────────────────────────────────────

    [Fact]
    public void StackedColumn_NegativeValues_StayInsidePlotAndMatchAxis()
    {
        var g = Render(Chart().StackNormal().XAxis("", "A").Series(s => s
            .AddColumn("One", new double[] { -60 })
            .AddColumn("Two", new double[] { -70 })));

        Assert.True(g.Rects[1].Bottom <= g.Plot.Bottom + 0.5,
            $"The stack ends at {g.Rects[1].Bottom}px but the plot ends at {g.Plot.Bottom}px.");
        SamePixel(g.Y(0), g.Rects[0].Y, "first segment starts at 0");
        SamePixel(g.Y(-60), g.Rects[0].Bottom, "first segment ends at -60");
        SamePixel(g.Y(-130), g.Rects[1].Bottom, "stack ends at -130");
    }

    [Fact]
    public void StackedColumn_MixedSigns_MatchAxis()
    {
        var g = Render(Chart().StackNormal().XAxis("", "A").Series(s => s
            .AddColumn("Up", new double[] { 40 })
            .AddColumn("Down", new double[] { -30 })
            .AddColumn("Up2", new double[] { 20 })
            .AddColumn("Down2", new double[] { -50 })));

        AssertInsidePlot(g);
        SamePixel(g.Y(40), g.Rects[0].Y, "40");
        SamePixel(g.Y(-30), g.Rects[1].Bottom, "-30");
        SamePixel(g.Y(60), g.Rects[2].Y, "40+20");
        SamePixel(g.Y(-80), g.Rects[3].Bottom, "-30-50");
    }

    [Fact]
    public void StackedColumn_PercentWithNegatives_StaysInsidePlotAndMatchesAxis()
    {
        var g = Render(Chart().StackPercent().XAxis("", "A").Series(s => s
            .AddColumn("Up", new double[] { 60 })
            .AddColumn("Down", new double[] { -40 })));

        Assert.True(g.Rects[1].Bottom <= g.Plot.Bottom + 0.5, "The negative share must stay inside the plot.");
        SamePixel(g.Y(60), g.Rects[0].Y, "+60%");
        SamePixel(g.Y(0), g.Rects[0].Bottom, "0%");
        SamePixel(g.Y(-40), g.Rects[1].Bottom, "-40%");
    }

    [Fact]
    public void StackedColumn_PercentAllPositive_KeepsZeroToHundredAxis()
    {
        var g = Render(Chart().StackPercent().XAxis("", "A").Series(s => s
            .AddColumn("One", new double[] { 60 })
            .AddColumn("Two", new double[] { 40 })));

        Assert.Equal(0, g.LeftTicks.Min(t => t.Value));
        Assert.Equal(100, g.LeftTicks.Max(t => t.Value));
    }

    [Fact]
    public void StackedColumn_InvertedAxis_MatchesAxis()
    {
        var g = Render(Chart().StackNormal().YAxisInverted().XAxis("", "A").Series(s => s
            .AddColumn("One", new double[] { 30 })
            .AddColumn("Two", new double[] { 70 })));

        SamePixel(g.Y(0), g.Rects[0].Y, "starts at 0 (top)");
        SamePixel(g.Y(30), g.Rects[0].Bottom, "30");
        SamePixel(g.Y(30), g.Rects[1].Y, "second segment starts at 30");
        SamePixel(g.Y(100), g.Rects[1].Bottom, "100");
    }

    [Fact]
    public void StackedColumn_LogAxis_MatchesAxis()
    {
        var g = Render(Chart().StackNormal().YAxisLogarithmic().XAxis("", "A").Series(s => s
            .AddColumn("One", new double[] { 60 })
            .AddColumn("Two", new double[] { 60 })));

        AssertInsidePlot(g);
        SamePixel(g.Y(60, log: true), g.Rects[0].Y, "60");
        SamePixel(g.Y(60, log: true), g.Rects[1].Bottom, "second segment starts at 60");
        SamePixel(g.Y(120, log: true), g.Rects[1].Y, "60+60");
    }

    // ── Stacked areas ────────────────────────────────────────────────────────

    [Fact]
    public void StackedArea_InvertedAxis_MatchesAxis()
    {
        var g = Render(Chart().StackNormal().YAxisInverted().XAxis("", Two).Series(s => s
            .AddArea("One", new double[] { 30, 30 })
            .AddArea("Two", new double[] { 70, 70 })));

        // Each area draws a fill path and a stroke along its upper boundary.
        SamePixel(g.Y(30), g.Paths[1][0].Y, "30");
        SamePixel(g.Y(100), g.Paths[3][0].Y, "100");
    }

    [Fact]
    public void StackedArea_PercentWithNegatives_StaysInsidePlot()
    {
        var g = Render(Chart().StackPercent().XAxis("", Two).Series(s => s
            .AddArea("Up", new double[] { 50, 50 })
            .AddArea("Down", new double[] { -50, -50 })));

        SamePixel(g.Y(50), g.Paths[1][0].Y, "+50%");
        SamePixel(g.Y(-50), g.Paths[3][0].Y, "-50%");
        Assert.True(g.Paths[3][0].Y <= g.Plot.Bottom + 0.5);
    }

    // ── Plain columns on an inverted axis ────────────────────────────────────

    [Fact]
    public void Column_InvertedAxis_GrowsFromZero()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", Two).Series(s => s.AddColumn("C", new double[] { 30, 100 })));

        SamePixel(g.Y(0), g.Rects[0].Y, "column starts at 0 (top)");
        SamePixel(g.Y(30), g.Rects[0].Bottom, "column ends at 30");
        SamePixel(g.Y(100), g.Rects[1].Bottom, "column ends at 100");
    }

    [Fact]
    public void Column_InvertedRankAxis_RestsOnThePlotBottom()
    {
        // Ranking charts (rank 1 at the top): zero is not on the scale, and rank 1 is the tallest column.
        var g = Render(Chart().YAxisInverted().YAxis("Rank", 1, 5).XAxis("", Two)
            .Series(s => s.AddColumn("Position", new double[] { 1, 4 })));

        SamePixel(g.Y(1), g.Rects[0].Y, "rank 1 reaches the top");
        SamePixel(g.Y(4), g.Rects[1].Y, "rank 4");
        Assert.All(g.Rects, r => SamePixel(g.Plot.Bottom, r.Bottom, "column base"));
    }

    [Fact]
    public void Area_InvertedAxis_FillsFromZero()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", Two).Series(s => s.AddArea("A", new double[] { 30, 100 })));

        SamePixel(g.Y(0), g.Paths[0][0].Y, "fill starts at 0 (top)");
        SamePixel(g.Y(30), g.Paths[0][1].Y, "30");
    }

    // ── Ranges ───────────────────────────────────────────────────────────────

    [Fact]
    public void ColumnRange_InvertedAxis_MatchesAxis()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", "A").Series(s =>
            s.AddColumnRange("R", new[] { new RangePoint(10, 60), new RangePoint(0, 100) })));

        SamePixel(g.Y(10), g.Rects[0].Y, "low end is on top");
        SamePixel(g.Y(60), g.Rects[0].Bottom, "high end is below");
    }

    [Fact]
    public void AreaRange_InvertedAxis_MatchesAxis()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", Two).Series(s =>
            s.AddAreaRange("R", new[] { new RangePoint(20, 80), new RangePoint(0, 100) })));

        SamePixel(g.Y(80), g.Paths[1][0].Y, "high boundary");
        SamePixel(g.Y(20), g.Paths[2][0].Y, "low boundary");
    }

    // ── Waterfall ────────────────────────────────────────────────────────────

    [Fact]
    public void Waterfall_Bars_MatchAxisTicks()
    {
        // Running totals: 500, 700, 600, then a total bar 0→600. The raw data never reaches 700.
        var g = Render(Chart().XAxis("", "Start", "Up", "Down", "Total").Series(s =>
            s.AddWaterfall("W", new double?[] { 500, 200, -100, 600 })));

        SamePixel(g.Y(500), g.Rects[0].Y, "500");
        SamePixel(g.Y(0), g.Rects[0].Bottom, "0");
        SamePixel(g.Y(700), g.Rects[1].Y, "500+200");
        SamePixel(g.Y(500), g.Rects[1].Bottom, "base 500");
        SamePixel(g.Y(600), g.Rects[2].Bottom, "700-100");
        SamePixel(g.Y(600), g.Rects[3].Y, "total 600");
    }

    [Fact]
    public void Waterfall_InvertedAxis_MatchesAxisTicks()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", "Start", "Up", "Total").Series(s =>
            s.AddWaterfall("W", new double?[] { 500, 200, 700 })));

        SamePixel(g.Y(0), g.Rects[0].Y, "0 (top)");
        SamePixel(g.Y(500), g.Rects[0].Bottom, "500");
        SamePixel(g.Y(700), g.Rects[1].Bottom, "700");
    }

    // ── Annotations and plot bands ───────────────────────────────────────────

    [Fact]
    public void Annotation_InvertedAxis_SitsOnTheAxisValue()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", Two)
            .Series(s => s.AddLine("L", new double[] { 20, 100 }))
            .Annotations(a => a.Circle(0, 20, 12)));

        SamePixel(g.Y(20), g.Circles.Single(c => c.R == 12).Cy, "annotation at 20");
    }

    [Fact]
    public void Annotation_LineWithoutCategories_SitsOnThePoint()
    {
        // Without categories, points are placed by index; an annotation at X=2 must follow.
        var g = Render(Chart()
            .Series(s => s.AddLine("L", new double[] { 10, 20, 30, 40, 50 }))
            .Annotations(a => a.Circle(2, 30, 12)));

        SamePixel((g.Plot.X + g.Plot.Right) / 2, g.Circles.Single(c => c.R == 12).Cx, "annotation at index 2");
    }

    [Fact]
    public void PlotBand_InvertedAxis_IsDrawnAtItsValues()
    {
        var g = Render(Chart().YAxisInverted().XAxis("", Two)
            .YAxis(y => y.PlotBands.Add(new PlotBand { From = 20, To = 60, Color = "#ABCDEF" }))
            .Series(s => s.AddLine("L", new double[] { 0, 100 })));

        var band = g.Elements("rect").SingleOrDefault(r => (string?)r.Attribute("fill") == "#ABCDEF");
        Assert.NotNull(band);
        SamePixel(g.Y(20), Num(band!, "y"), "band start");
        SamePixel(g.Y(60), Num(band!, "y") + Num(band!, "height"), "band end");
    }

    // ── Log floor ────────────────────────────────────────────────────────────

    [Fact]
    public void Candlestick_LogAxis_StartsAtTheDataDecade()
    {
        var g = Render(Chart().YAxisLogarithmic().XAxis("", Two).Series(s => s.AddCandlestick("P", new[]
        {
            new OhlcPoint(1100, 1500, 1000, 1400), new OhlcPoint(1400, 2000, 1300, 1900)
        })));

        Assert.Equal(1000, g.LeftTicks.Min(t => t.Value));
    }

    [Fact]
    public void BoxPlot_LogAxis_StartsAtTheDataDecade()
    {
        var g = Render(Chart().YAxisLogarithmic().XAxis("", "A").Series(s => s.AddBoxPlot("P", new[]
        {
            new BoxPlotPoint(100, 200, 300, 400, 900)
        })));

        Assert.Equal(100, g.LeftTicks.Min(t => t.Value));
    }

    // ── Stacked bars ─────────────────────────────────────────────────────────

    [Fact]
    public void StackedBar_MixedSigns_MatchAxis()
    {
        var g = Render(Chart().StackNormal().XAxis("", "A").Series(s => s
            .AddBar("Down", new double[] { -60 })
            .AddBar("Up", new double[] { 70 })
            .AddBar("Down2", new double[] { -20 })));

        Assert.True(g.Rects.Min(r => r.X) >= g.Plot.X - 0.5, "Negative bars must stay inside the plot.");
        SamePixel(g.X(-60), g.Rects[0].X, "-60");
        SamePixel(g.X(0), g.Rects[0].Right, "0");
        SamePixel(g.X(70), g.Rects[1].Right, "70");
        SamePixel(g.X(-80), g.Rects[2].X, "-60-20");
    }

    [Fact]
    public void StackedBar_PercentWithNegatives_MatchesAxis()
    {
        var g = Render(Chart().StackPercent().XAxis("", "A").Series(s => s
            .AddBar("Up", new double[] { 60 })
            .AddBar("Down", new double[] { -40 })));

        SamePixel(g.X(60), g.Rects[0].Right, "+60%");
        SamePixel(g.X(-40), g.Rects[1].X, "-40%");
        Assert.True(g.Rects[1].X >= g.Plot.X - 0.5);
    }

    [Fact]
    public void StackedBar_HonoursExplicitRange()
    {
        var g = Render(Chart().StackNormal().YAxis("", 0, 500).XAxis("", "A").Series(s => s
            .AddBar("One", new double[] { 60 })
            .AddBar("Two", new double[] { 40 })));

        Assert.Equal(500, g.BottomTicks.Max(t => t.Value));
        SamePixel(g.X(100), g.Rects[1].Right, "stack ends at 100");
    }

    [Fact]
    public void StackedBar_InvertedAxis_MatchesAxis()
    {
        var g = Render(Chart().StackNormal().YAxisInverted().XAxis("", "A").Series(s => s
            .AddBar("One", new double[] { 30 })
            .AddBar("Two", new double[] { 70 })));

        Assert.True(g.X(0) > g.X(100), "An inverted value axis runs right to left on a bar chart.");
        SamePixel(g.X(0), g.Rects[0].Right, "0");
        SamePixel(g.X(30), g.Rects[0].X, "30");
        SamePixel(g.X(100), g.Rects[1].X, "100");
    }
}
