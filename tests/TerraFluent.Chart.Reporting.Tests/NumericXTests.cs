using System.Globalization;
using System.Text.RegularExpressions;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Points that carry their own X value: each mark must sit where the X axis says it is.</summary>
public class NumericXTests
{
    private static readonly XYPoint[] Uneven = { new(0, 10), new(1, 20), new(10, 40) };

    private static ChartBuilder Chart() => ChartBuilder.Create().Size(600, 400).HideLegend();

    private static SvgGeometry Draw(ChartBuilder chart) => Parse(chart.AsStatic().RenderToSvg());

    private static void AssertAt(SvgGeometry g, IEnumerable<double> actual, params double[] xValues)
    {
        var pixels = actual.ToList();
        Assert.Equal(xValues.Length, pixels.Count);
        for (int i = 0; i < pixels.Count; i++) SamePixel(g.X(xValues[i]), pixels[i], $"point {i}");
    }

    // ── Where marks are drawn ────────────────────────────────────────────────

    [Fact]
    public void Line_IsSpacedByX()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", Uneven)));
        AssertAt(g, g.Paths[0].Select(p => p.X), 0, 1, 10);
        SamePixel(g.Y(20), g.Paths[0][1].Y);
    }

    [Fact]
    public void Scatter_IsSpacedByX()
    {
        var g = Draw(Chart().Series(s => s.AddScatter("s", Uneven)));
        AssertAt(g, g.Dots.Select(c => c.Cx), 0, 1, 10);
    }

    [Fact]
    public void Area_IsSpacedByX()
    {
        var g = Draw(Chart().Series(s => s.AddArea("s", Uneven)));
        AssertAt(g, g.Paths[1].Select(p => p.X), 0, 1, 10);
    }

    [Fact]
    public void Columns_StandAtX_AndFitTheSmallestGap()
    {
        var g = Draw(Chart().Series(s => s.AddColumn("s", Uneven)));

        AssertAt(g, g.Rects.Select(r => r.CenterX), 0, 1, 10);
        double unit = g.X(1) - g.X(0);
        Assert.All(g.Rects, r => Assert.InRange(r.Width, unit * 0.5, unit));
        Assert.All(g.Rects, r => Assert.True(r.X >= g.Plot.X && r.Right <= g.Plot.Right, "a column is cut off"));
    }

    [Fact]
    public void ColumnsOfTwoSeries_StandNextToEachOther()
    {
        var g = Draw(Chart().Series(s => s.AddColumn("a", Uneven).AddColumn("b", Uneven)));

        for (int i = 0; i < 3; i++)
        {
            SamePixel(g.Rects[i].Right, g.Rects[i + 3].X, "second column starts where the first ends");
            SamePixel(g.X(Uneven[i].X), g.Rects[i].Right, "the pair is centred on its X value");
        }
    }

    [Fact]
    public void Spline_NeverRunsBackwards()
    {
        var svg = Chart().AsStatic().Series(s => s.AddSpline("s", new XYPoint[] { new(0, 0), new(100, 50), new(101, 0), new(102, 60), new(200, 5) })).RenderToSvg();
        string d = Regex.Match(svg, " d=\"(M[^\"]* C[^\"]*)\"").Groups[1].Value;
        var p = Regex.Matches(d, @"(-?[\d.]+),(-?[\d.]+)").Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(13, p.Count);   // start + 4 × (two control points and an end)
        for (int i = 1; i < p.Count; i++)
            Assert.True(p[i] >= p[i - 1], $"control point {i} goes back from {p[i - 1]} to {p[i]}");
    }

    [Fact]
    public void SeriesWithDifferentX_ShareOneAxis()
    {
        var g = Draw(Chart().Series(s => s
            .AddLine("a", new XYPoint[] { new(0, 1), new(4, 2) })
            .AddLine("b", new XYPoint[] { new(2, 1), new(3, 2), new(8, 3) })));

        AssertAt(g, g.Paths[0].Select(p => p.X), 0, 4);
        AssertAt(g, g.Paths[1].Select(p => p.X), 2, 3, 8);
    }

    [Fact]
    public void SeriesWithoutX_IsPlacedByIndex()
    {
        var g = Draw(Chart().Series(s => s
            .AddLine("a", new XYPoint[] { new(0, 1), new(5, 2) })
            .AddLine("b", new double[] { 1, 2, 3 })));

        AssertAt(g, g.Paths[1].Select(p => p.X), 0, 1, 2);
    }

    [Fact]
    public void Bubbles_ShareTheAxis()
    {
        var g = Draw(Chart().Series(s => s
            .AddLine("a", Uneven)
            .AddBubble("b", new[] { new BubblePoint(5, 20, 1), new BubblePoint(12, 30, 2) })));

        AssertAt(g, g.Paths[0].Select(p => p.X), 0, 1, 10);
        AssertAt(g, g.Dots.TakeLast(2).Select(c => c.Cx), 5, 12);
    }

    [Fact]
    public void WithCategories_XCountsThem()
    {
        var g = Draw(Chart().XAxis("", "a", "b", "c").Series(s => s.AddScatter("s", new XYPoint[] { new(0, 1), new(1.5, 2), new(2, 3) })));

        var labels = g.BottomLabels;
        SamePixel(labels[0].X, g.Dots[0].Cx);
        SamePixel((labels[1].X + labels[2].X) / 2, g.Dots[1].Cx);
        SamePixel(labels[2].X, g.Dots[2].Cx);
    }

    [Fact]
    public void HiddenSeries_DoNotStretchTheAxis()
    {
        var chart = Chart().Series(s => s.AddLine("a", Uneven).AddLine("b", new XYPoint[] { new(1000, 1) }));
        chart.GetOptions().Series[1].Visible = false;
        Assert.Equal(10, Draw(chart).BottomTicks.Max(t => t.Value));
    }

    // ── Axis ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Ticks_ReachBothEndsOfTheAxis()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", new XYPoint[] { new(3, 1), new(97, 2) })));

        Assert.Equal(new double[] { 0, 20, 40, 60, 80, 100 }, g.BottomTicks.Select(t => t.Value));
        SamePixel(g.Plot.X, g.BottomTicks[0].Position);
        SamePixel(g.Plot.Right, g.BottomTicks[^1].Position);
    }

    [Fact]
    public void MinMaxAndInterval_AreUsed()
    {
        var g = Draw(Chart().XAxis(x => { x.Min = -5; x.Max = 15; x.TickInterval = 5; }).Series(s => s.AddLine("s", Uneven)));

        Assert.Equal(new double[] { -5, 0, 5, 10, 15 }, g.BottomTicks.Select(t => t.Value));
        SamePixel(g.Plot.X, g.BottomTicks[0].Position);
        AssertAt(g, g.Paths[0].Select(p => p.X), 0, 1, 10);
    }

    [Fact]
    public void OnePoint_IsInTheMiddle()
    {
        var g = Draw(Chart().Series(s => s.AddScatter("s", new XYPoint[] { new(5, 1) })));
        SamePixel(g.Plot.CenterX, g.Dots[0].Cx);
        AssertAt(g, g.Dots.Select(c => c.Cx), 5);
    }

    [Fact]
    public void Years_AreNotAbbreviated()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", new XYPoint[] { new(2020, 1), new(2025, 2) })));
        Assert.Equal(new[] { "2020", "2021", "2022", "2023", "2024", "2025" }, g.BottomLabels.Select(l => l.Text));
    }

    [Fact]
    public void RoundThousands_StillAre()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", new XYPoint[] { new(0, 1), new(5000, 2) })));
        Assert.Equal(new[] { "0", "1k", "2k", "3k", "4k", "5k" }, g.BottomLabels.Select(l => l.Text));
    }

    [Fact]
    public void LabelFormat_AppliesToTicksAndTooltips()
    {
        var chart = Chart().XAxisFormat("{value} km").Series(s => s.AddLine("s", Uneven));
        Assert.Equal("10 km", Draw(chart).BottomLabels[^1].Text);
        Assert.Contains("data-xlabel=\"10 km\"", chart.AsInteractive().RenderToSvg());
    }

    [Fact]
    public void LongLabels_DoNotOverlap()
    {
        var g = Draw(Chart().Size(400, 300).XAxisFormat("{value:N0} kilometres").Series(s => s.AddLine("s", new XYPoint[] { new(0, 1), new(100000, 2) })));

        Assert.True(g.BottomLabels.Count >= 2);
        AssertNoOverlap(g);
    }

    internal static void AssertNoOverlap(SvgGeometry g)
    {
        var labels = g.BottomLabels;
        for (int i = 1; i < labels.Count; i++)
        {
            double halves = (labels[i - 1].Text.Length + labels[i].Text.Length) * 12 * 0.6 / 2;
            Assert.True(labels[i].X - labels[i - 1].X >= halves, $"'{labels[i - 1].Text}' and '{labels[i].Text}' overlap");
        }
    }

    [Fact]
    public void Bubbles_HaveXLabelsWithoutATickInterval()
    {
        var g = Draw(Chart().Series(s => s.AddBubble("b", new[] { new BubblePoint(5, 20, 1), new BubblePoint(45, 30, 2) })));
        Assert.True(g.BottomTicks.Count >= 5);
        AssertAt(g, g.Dots.Select(c => c.Cx), 5, 45);
    }

    [Fact]
    public void LinesByIndex_StayUnlabelled()
        => Assert.Empty(Draw(Chart().Series(s => s.AddLine("s", new double[] { 1, 2, 3 }))).BottomLabels);

    // ── Missing values ───────────────────────────────────────────────────────

    [Fact]
    public void MissingY_LeavesAGap()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", new XYPoint[] { new(0, 1), new(1, 2), new(2, null), new(3, 4), new(9, 5) })));
        AssertAt(g, g.Paths[0].Select(p => p.X), 0, 1);
        AssertAt(g, g.Paths[1].Select(p => p.X), 3, 9);
    }

    [Theory]
    [InlineData(GapPolicy.Break)]
    [InlineData(GapPolicy.Connect)]
    [InlineData(GapPolicy.Zero)]
    public void PointsWithoutAUsableX_AreLeftOut(GapPolicy policy)
    {
        foreach (var add in new Action<ChartSeriesBuilder, XYPoint[]>[]
        {
            (s, p) => s.AddLine("s", p, c => c.NullGap(policy)), (s, p) => s.AddSpline("s", p, c => c.NullGap(policy)),
            (s, p) => s.AddArea("s", p, c => c.NullGap(policy)), (s, p) => s.AddColumn("s", p), (s, p) => s.AddScatter("s", p),
        })
        {
            var points = new XYPoint[] { new(0, 1), new(double.NaN, 2), new(double.PositiveInfinity, 3), new(4, 4) };
            string svg = Chart().AsInteractive().Series(s => add(s, points)).RenderToSvg();

            Assert.DoesNotContain("NaN", svg);
            Assert.DoesNotContain("Infinity", svg);
            Assert.DoesNotContain("\u221e", svg);
            Assert.Equal(2, Regex.Matches(svg, "class=\"data-point\"").Count);
        }
    }

    [Fact]
    public void FewerXValuesThanData_LeavesTheRestOut()
    {
        var chart = Chart().Series(s => s.AddLine("s", new double[] { 1, 2, 3 }));
        chart.GetOptions().Series[0].XValues.AddRange(new double[] { 5, 9 });
        var g = Draw(chart);
        AssertAt(g, g.Paths[0].Select(p => p.X), 5, 9);
    }

    // ── What is drawn over the plot ──────────────────────────────────────────

    [Fact]
    public void AnnotationsBandsAndLines_UseTheSameScale()
    {
        var g = Draw(Chart()
            .Annotations(a => a.Circle(1, 20, 5))
            .XAxis(x =>
            {
                x.PlotLines.Add(new PlotLine { Value = 1, Color = "#111111" });
                x.PlotBands.Add(new PlotBand { From = 1, To = 10, Color = "#222222" });
            })
            .Series(s => s.AddLine("s", Uneven)));

        SamePixel(g.X(1), g.Circles[^1].Cx, "annotation");
        SamePixel(g.X(1), Num(g.Elements("line").Single(l => (string?)l.Attribute("stroke") == "#111111"), "x1"), "plot line");
        var band = g.Elements("rect").Single(r => (string?)r.Attribute("fill") == "#222222");
        SamePixel(g.X(1), Num(band, "x"), "band start");
        SamePixel(g.X(10), Num(band, "x") + Num(band, "width"), "band end");
    }

    [Fact]
    public void TrendLine_FollowsX()
    {
        // The values lie on a straight line over X, so the trend must run through all of them.
        var g = Draw(Chart().Series(s => s.AddLine("s", new XYPoint[] { new(0, 10), new(1, 12), new(10, 30) }, c => c.AutoInsight(a => a.TrendLine()))));

        var trend = g.Elements("line").Single(l => (string?)l.Attribute("stroke-dasharray") == "6,3");
        SamePixel(g.X(0), Num(trend, "x1"));
        SamePixel(g.Y(10), Num(trend, "y1"));
        SamePixel(g.X(10), Num(trend, "x2"));
        SamePixel(g.Y(30), Num(trend, "y2"));
    }

    // ── Stacking ─────────────────────────────────────────────────────────────

    [Fact]
    public void Stacks_AreFormedByX_NotByIndex()
    {
        var g = Draw(Chart().StackNormal().Series(s => s
            .AddColumn("a", new XYPoint[] { new(1, 10), new(3, 10) })
            .AddColumn("b", new XYPoint[] { new(2, 5), new(3, 5) })));

        AssertAt(g, g.Rects.Select(r => r.CenterX), 1, 3, 2, 3);
        SamePixel(g.Y(0), g.Rects[2].Bottom, "nothing to stand on at X = 2");
        SamePixel(g.Y(10), g.Rects[3].Bottom, "stands on series a at X = 3");
        SamePixel(g.Y(15), g.Rects[3].Y, "the total at X = 3");
        SamePixel(g.Plot.Y, g.Rects[3].Y, "the axis ends at the highest total");
    }

    [Fact]
    public void PercentStacks_AreFormedByX()
    {
        var g = Draw(Chart().StackPercent().Series(s => s
            .AddArea("a", new XYPoint[] { new(1, 10), new(3, 10) })
            .AddArea("b", new XYPoint[] { new(2, 5), new(3, 30) })));

        var b = g.Paths[3];   // fill and line of a, then of b
        SamePixel(g.Y(100), b[0].Y);
        SamePixel(g.Y(100), b[1].Y);
        SamePixel(g.Y(25), g.Paths[1][1].Y);
    }

    [Fact]
    public void StackedColumns_RoundOnlyTheTopmostSegment()
    {
        string svg = Chart().StackNormal().AsStatic().Series(s => s
            .AddColumn("a", new XYPoint[] { new(1, 10), new(3, 10) }, c => c.BorderRadius(4))
            .AddColumn("b", new XYPoint[] { new(2, 5), new(3, 5) }, c => c.BorderRadius(4))).RenderToSvg();

        // At X = 3 series b lies on a, so only a's segment there has square corners.
        Assert.Equal(3, Regex.Matches(svg, "<path clip-path").Count);
        Assert.Single(Regex.Matches(svg, "<rect clip-path"));
    }

    /// <summary>Dots on the plot edge are drawn whole; those outside an explicit range stay hidden.</summary>
    [Theory]
    [InlineData(MarkerSymbol.Circle, "circle")]
    [InlineData(MarkerSymbol.Diamond, "polygon")]
    public void ScatterDots_AreCutOffOnlyOutsideTheAxis(MarkerSymbol symbol, string element)
    {
        foreach (var mode in new Func<ChartBuilder, ChartBuilder>[] { c => c.AsStatic(), c => c.AsAnimated().Animate() })
        {
            string svg = mode(Chart().XAxis(x => { x.Min = 0; x.Max = 10; })).HideLegend().Series(s => s
                .AddScatter("s", new XYPoint[] { new(0, 0), new(5, 4), new(10, 8), new(12, 2) }, c => c.MarkerSymbol(symbol))).RenderToSvg();
            Assert.Single(Regex.Matches(svg, $"<{element} [^>]*clip-path="));
        }
    }

    [Fact]
    public void DumbbellDots_AreWholeAtTheEdge()
    {
        string svg = Chart().AsStatic().Series(s => s.AddDumbbell("s", new RangePoint[] { new(0, 5), new(3, 8) })).RenderToSvg();
        Assert.Empty(Regex.Matches(svg, "<circle [^>]*clip-path="));
    }

    /// <summary>Bubbles are whole, on the canvas and clear of the header, however large the chart is.</summary>
    [Theory]
    [InlineData(640, 360, false)]
    [InlineData(1400, 1000, false)]
    [InlineData(1400, 1000, true)]
    public void Bubbles_AreWholeAtTheEdge(int width, int height, bool topLegend)
    {
        var chart = ChartBuilder.Create().Size(width, height).AsStatic().Title("T").Subtitle("S").Series(s => s
            .AddBubble("s", new BubblePoint[] { new(0, 0, 5), new(20, 35, 5), new(10, 20, 1) }));
        if (topLegend) chart.Legend(l => l.AtTop());
        string svg = chart.RenderToSvg();
        var g = SvgGeometry.Parse(svg);

        Assert.Empty(Regex.Matches(svg, "<circle [^>]*clip-path="));
        Assert.All(g.Circles, c => Assert.InRange(c.Cx, c.R, width - c.R));
        SamePixel(g.X(20), g.Circles[1].Cx);
        SamePixel(g.Y(20), g.Circles[2].Cy);
        var shift = Regex.Match(svg, @"translate\(0,(\d+)\)");
        double moved = shift.Success ? int.Parse(shift.Groups[1].Value) : 0;
        Assert.True(g.Circles[1].Cy + moved - g.Circles[1].R > 62, "clear of the subtitle");
    }

    /// <summary>The axis title stays above the legend when the plot moves down for a wrapped title or a bubble.</summary>
    [Fact]
    public void AxisTitle_StaysAboveTheLegend_WhenThePlotMovesDown()
    {
        string longTitle = string.Join(" ", Enumerable.Repeat("A long title that wraps", 9));
        foreach (var chart in new[]
        {
            ChartBuilder.Create().Size(640, 400).Title(longTitle).Series(s => s.AddLine("L", new double[] { 1, 2 })),
            ChartBuilder.Create().Size(640, 400).Title(longTitle).Series(s => s.AddBar("L", new double[] { 1, 2 })).YAxis(y => y.Title = "Axis"),
            ChartBuilder.Create().Size(1400, 1000).Title("T").Subtitle("S").Series(s => s.AddBubble("L", new BubblePoint[] { new(0, 0, 5), new(20, 35, 5) })),
        })
        {
            string svg = chart.AsStatic().XAxis(x => x.Title = "Axis").RenderToSvg();
            var g = SvgGeometry.Parse(svg);
            double shift = int.Parse(Regex.Match(svg, @"translate\(0,(\d+)\)").Groups[1].Value);
            double title = g.Texts("axis-title").Where(t => t.Attribute("transform") == null).Max(t => Num(t, "y")) + shift;
            Assert.True(title < Num(g.Texts("legend-label").Single(), "y") - 10, $"axis title at {title}");
        }
    }

    [Fact]
    public void Bubbles_OutsideTheAxis_AreStillCutOff()
    {
        string svg = Chart().AsStatic().XAxis(x => { x.Min = 0; x.Max = 10; }).Series(s => s
            .AddBubble("s", new BubblePoint[] { new(5, 5, 1), new(10.1, 5, 1) })).RenderToSvg();
        Assert.Single(Regex.Matches(svg, "<circle [^>]*clip-path="));
    }

    // ── Text ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Tooltips_StateTheX()
    {
        string svg = Chart().AsInteractive().Series(s => s.AddLine("s", new XYPoint[] { new(0.5, 1), new(2026, 2) })).RenderToSvg();
        Assert.Contains("data-xlabel=\"0.5\"", svg);
        Assert.Contains("data-xlabel=\"2026\"", svg);
    }

    private static string[] TooltipLines(string svg)
        => Regex.Matches(svg, "<text class=\"tooltip-text\"[^>]*>([^<]*)<").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();

    [Fact]
    public void Tooltips_ShowTheX_AboveTheValue()
    {
        string svg = Chart().AsAnimated().Series(s => s.AddLine("s", new XYPoint[] { new(0.5, 1), new(2026, 2) })).RenderToSvg();
        Assert.Equal(new[] { "0.5", "s: 1", "2026", "s: 2" }, TooltipLines(svg));
    }

    [Fact]
    public void Tooltips_ShowTheX_OnEveryTypeThatHasOne()
    {
        var p = new XYPoint[] { new(1.5, 1), new(4, 2) };
        var charts = new Action<ChartSeriesBuilder>[]
        {
            s => s.AddSpline("s", p), s => s.AddArea("s", p), s => s.AddColumn("s", p), s => s.AddScatter("s", p),
            s => s.AddBubble("s", new[] { new BubblePoint(1.5, 1, 1), new BubblePoint(4, 2, 2) })
        };
        foreach (var add in charts)
        {
            Assert.Equal(new[] { "1.5", "s: 1", "4", "s: 2" }, TooltipLines(Chart().AsAnimated().Series(add).RenderToSvg()));
        }

        Assert.Equal(new[] { "1.5", "s: 1", "4", "s: 2" },
            TooltipLines(Chart().AsAnimated().StackNormal().Series(s => s.AddColumn("s", p)).RenderToSvg()));
    }

    /// <summary>A format chosen by the caller is used as it is.</summary>
    [Fact]
    public void Tooltips_KeepTheFormatOfTheCaller()
    {
        string Svg(Action<TooltipBuilder> t) => Chart().AsAnimated().Tooltip(t)
            .Series(s => s.AddLine("s", new XYPoint[] { new(1.5, 1) })).RenderToSvg();

        Assert.Equal(new[] { "s: 1" }, TooltipLines(Svg(t => t.Format("{label}: {value}"))));
        Assert.Equal(new[] { "s at 1.5 = 1" }, TooltipLines(Svg(t => t.Format("{series} at {x} = {value}"))));
        Assert.Equal(new[] { "Speed 1.5", "s: 1" }, TooltipLines(Svg(t => t.HeaderFormat("Speed {x}"))));
    }

    /// <summary>Categories stand right below the mark, so the tooltip only shows them on request.</summary>
    [Fact]
    public void Tooltips_ShowTheCategory_OnRequest()
    {
        ChartBuilder Quarters() => Chart().AsAnimated().XAxis("", "Q1", "Q2").Series(s => s.AddColumn("s", new double[] { 1, 2 }));

        Assert.Equal(new[] { "s: 1", "s: 2" }, TooltipLines(Quarters().RenderToSvg()));
        Assert.Equal(new[] { "Q1", "s: 1", "Q2", "s: 2" }, TooltipLines(Quarters().Tooltip(t => t.HeaderFormat("{x}")).RenderToSvg()));
    }

    /// <summary>The script pairs points of a shared tooltip by data-x where there is one.</summary>
    [Fact]
    public void PointsAtTheSameX_ArePairedForSharedTooltips()
    {
        string svg = Chart().AsInteractive().Tooltip(t => t.EnableShared()).Series(s => s
            .AddLine("a", new XYPoint[] { new(1, 1), new(2.5, 2) })
            .AddLine("b", new XYPoint[] { new(2.5, 3), new(7, 4) })).RenderToSvg();

        Assert.Equal(2, Regex.Matches(svg, " data-x=\"2.5\"").Count);
        Assert.Contains("el.hasAttribute('data-x')", svg);
        Assert.DoesNotContain(" data-x=\"", ChartBuilder.Create().AsInteractive().Series(s => s.AddLine("a", new double[] { 1, 2 })).RenderToSvg());
    }

    [Fact]
    public void DataTable_HasOneRowPerX()
    {
        var g = Draw(Chart().HideCredits().ShowDataTable().Series(s => s
            .AddLine("a", new XYPoint[] { new(3, 30), new(1, 10) })
            .AddLine("b", new XYPoint[] { new(1, 11), new(2, 22) })));

        double top = g.Height - (4 * 20 + 16);
        var cells = g.Elements("text").Where(t => (string?)t.Attribute("font-size") is not null && Num(t, "y") > top)
            .GroupBy(t => Num(t, "y")).OrderBy(r => r.Key).Select(r => string.Join("|", r.OrderBy(t => Num(t, "x")).Select(t => t.Value))).ToList();
        Assert.Equal(new[] { "a|b", "1|10|11", "2|\u2014|22", "3|30|\u2014" }, cells);
    }

    [Fact]
    public void Description_StatesTheXRange()
        => Assert.Contains("X axis from 0 to 10.", Chart().Series(s => s.AddLine("s", Uneven)).RenderToSvg());

    [Fact]
    public void DataTable_ListsAValueThatOccursTwiceInTwoRows()
    {
        var g = Draw(Chart().HideCredits().ShowDataTable().Series(s => s.AddScatter("a", new XYPoint[] { new(1, 10), new(1, 20) })));
        Assert.Contains(g.Elements("text"), t => t.Value == "10");
        Assert.Contains(g.Elements("text"), t => t.Value == "20");
        Assert.Equal(400 + 3 * 20 + 16, g.Height);
    }

    // ── Options ──────────────────────────────────────────────────────────────

    [Fact]
    public void XValues_SurviveJsonAndClone()
    {
        var chart = Chart().Series(s => s.AddLine("s", Uneven));
        Assert.Equal(new double[] { 0, 1, 10 }, chart.GetOptions().Clone().Series[0].XValues);
#if LIBRARY_NET6_OR_GREATER
        Assert.Equal(new double[] { 0, 1, 10 }, ChartBuilder.FromJson(chart.GetOptions().ToJson()).GetOptions().Series[0].XValues);
#endif
    }

    [Fact]
    public void Points_AreStoredWithTheirType()
    {
        var o = Chart().Series(s => s.AddLine("a", Uneven).AddSpline("b", Uneven).AddArea("c", Uneven).AddColumn("d", Uneven).AddScatter("e", Uneven, c => c.Color("#abc"))).GetOptions();
        Assert.Equal(new[] { ChartType.Line, ChartType.Spline, ChartType.Area, ChartType.Column, ChartType.Scatter }, o.Series.Select(s => s.Type));
        Assert.All(o.Series, s => Assert.Equal(new double?[] { 10, 20, 40 }, s.Data));
        Assert.Equal("#abc", o.Series[4].Color);
        Assert.Equal(AxisType.Linear, o.XAxis.Type);
    }

    [Fact]
    public void Bind_ReadsX()
    {
        var items = new[] { (Km: 0m, Speed: 10), (Km: 2.5m, Speed: 20) };
        var chart = Chart().Bind(items, b => b.AddLine("before", x => x.Speed).X(x => x.Km).AddScatter("after", x => x.Speed));
        Assert.All(chart.GetOptions().Series, s => Assert.Equal(new[] { 0, 2.5 }, s.XValues));
    }

    [Fact]
    public void Bind_X_IsForSeriesWithAnXAxis()
    {
        var items = new[] { 1, 2 };
        var ex = Assert.Throws<InvalidOperationException>(() => Chart().Bind(items, b => b.X(x => x).AddBar("bars", x => x)));
        Assert.Contains("bars", ex.Message);
        Assert.Throws<ArgumentException>(() => Chart().Bind(new[] { 'a' }, b => b.X(x => x).AddLine("s", x => 1)));
    }

    // ── Data quality ─────────────────────────────────────────────────────────

    [Fact]
    public void DataQuality_ReportsUnusableAndUnsortedX()
    {
        DataQualityReport Check(params XYPoint[] p) => Chart().Series(s => s.AddLine("s", p)).AnalyzeDataQuality();

        Assert.Contains(Check(new(0, 1), new(double.NaN, 2)).Warnings, w => w.Category == "MissingXValues");
        Assert.Contains(Check(new(0, 1), new(5, 2), new(3, 2)).Warnings, w => w.Category == "UnsortedXValues");
        Assert.DoesNotContain(Check(Uneven).Warnings, w => w.Category is "MissingXValues" or "UnsortedXValues");
        Assert.DoesNotContain(Chart().Series(s => s.AddScatter("s", new XYPoint[] { new(5, 2), new(3, 2) })).AnalyzeDataQuality().Warnings,
            w => w.Category == "UnsortedXValues");
    }
}
