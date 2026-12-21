using System.Globalization;
using System.Xml.Linq;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Values the caller sets must reach the SVG as set: ratios unrounded, alignment and culture applied.</summary>
public class FormattingTests
{
    private static ChartBuilder Chart() =>
        ChartBuilder.Create().Size(600, 400).AsStatic().HideLegend().HideCredits().XAxis("", "A", "B");

    /// <summary>Not built on <see cref="Chart"/>: static mode switches animation off for good.</summary>
    private static ChartBuilder AnimatedChart(int milliseconds = 1000) =>
        ChartBuilder.Create().Size(600, 400).AsAnimated().HideLegend().HideCredits().XAxis("", "A", "B")
            .Animation(a => a.Duration(milliseconds));

    private static SvgGeometry Render(ChartBuilder chart)
    {
        string svg = chart.RenderToSvg();
        SvgAssert.WellFormed(svg);
        return SvgGeometry.Parse(svg);
    }

    private static IEnumerable<string?> Attributes(SvgGeometry g, string element, string attribute) =>
        g.Elements(element).Select(e => (string?)e.Attribute(attribute)).Where(v => v != null);

    // ── Ratios ───────────────────────────────────────────────────────────────

    public static TheoryData<string> OpacitySeries => new() { "Area", "StackedArea", "AreaRange", "Radar", "BoxPlot" };

    [Theory]
    [MemberData(nameof(OpacitySeries))]
    public void FillOpacity_IsNotRounded(string type)
    {
        Assert.Contains("0.05", Attributes(Render(WithOpacity(Chart(), type)), "path", "fill-opacity")
            .Concat(Attributes(Render(WithOpacity(Chart(), type)), "rect", "fill-opacity")));
    }

    [Theory]
    [InlineData("Area")]
    [InlineData("StackedArea")]
    [InlineData("AreaRange")]
    public void AnimatedFillOpacity_EndsAtTheRequestedValue(string type)
    {
        var g = Render(WithOpacity(AnimatedChart(), type));

        Assert.Contains(g.Elements("animate"), a => (string?)a.Attribute("attributeName") == "fill-opacity" && (string?)a.Attribute("to") == "0.05");
    }

    private static ChartBuilder WithOpacity(ChartBuilder chart, string type)
    {
        if (type == "StackedArea") chart.StackNormal();
        void Set(SeriesBuilder c) => c.FillOpacity(0.05);
        return chart.Series(s => _ = type switch
        {
            "Area" or "StackedArea" => s.AddArea("S", new double[] { 1, 2 }, Set),
            "AreaRange" => s.AddAreaRange("S", new RangePoint[] { new(1, 2), new(2, 3) }, Set),
            "Radar" => s.AddRadar("S", new double[] { 1, 2, 3 }, Set),
            _ => s.AddBoxPlot("S", new BoxPlotPoint[] { new(1, 2, 3, 4, 5) }, Set),
        });
    }

    [Fact]
    public void Gradient_KeepsAngleOffsetsAndOpacities()
    {
        var fill = new SeriesFill
        {
            Kind = SeriesFillKind.LinearGradient, Angle = 45, Opacity = 0.75,
            Stops = { new GradientStop(0.05, "#ff0000", 0.25), new GradientStop(0.95, "#0000ff", 1) },
        };
        var g = Render(Chart().Series(s => s.AddColumn("S", new double[] { 1, 2 }, c => c.Fill(fill))));

        // 45°: half the diagonal either side of the centre, i.e. 0.5 ± cos(45°)/2.
        var gradient = g.Elements("linearGradient").Single();
        Assert.Equal(0.1464, Num(gradient, "x1"), 4);
        Assert.Equal(0.8536, Num(gradient, "x2"), 4);
        Assert.Equal(new[] { 0.05, 0.95 }, g.Elements("stop").Select(s => Num(s, "offset")));
        Assert.Equal("0.25", (string?)g.Elements("stop").First().Attribute("stop-opacity"));
        Assert.Contains("0.75", Attributes(g, "path", "fill-opacity").Concat(Attributes(g, "rect", "fill-opacity")));
    }

    [Theory]
    [InlineData(37, "0.37")]
    [InlineData(4, "0.04")]
    public void Gauge_ArcMatchesTheValue(double value, string share)
    {
        var g = Render(Chart().Series(s => s.AddGauge("G", value)));

        Assert.Contains($"{share} 2", Attributes(g, "path", "stroke-dasharray"));
    }

    [Fact]
    public void AnimationDuration_IsNotRounded()
    {
        var g = Render(AnimatedChart(250).Series(s => s.AddColumn("S", new double[] { 1, 2 })));

        Assert.All(Attributes(g, "animate", "dur"), d => Assert.Equal("0.25s", d));
        Assert.NotEmpty(Attributes(g, "animate", "dur"));
    }

    [Fact]
    public void FunnelStages_AppearOneAfterAnother()
    {
        var g = Render(AnimatedChart(500).Series(s => s.AddFunnel("S", new double[] { 9, 8, 7, 6, 5, 4, 3, 2 })));

        var begins = Attributes(g, "animate", "begin").ToList();
        Assert.Equal(8, begins.Count);
        Assert.Equal(begins.Distinct(), begins);
    }

    // ── Title alignment ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("left", "start", 32)]
    [InlineData("center", "middle", 300)]
    [InlineData("right", "end", 568)]
    [InlineData("Right", "end", 568)]
    public void TitleAndSubtitle_FollowAlign(string align, string anchor, double x)
    {
        var options = Chart().Title("A title long enough to need more than one line at this chart width, surely")
            .Subtitle("Subtitle").Series(s => s.AddLine("S", new double[] { 1, 2 })).Build();
        options.Title.Align = align;
        options.Subtitle.Align = align;
        var g = SvgGeometry.Parse(new Rendering.SvgRenderer().Render(options));

        var texts = g.Texts("chart-title").Concat(g.Texts("chart-subtitle")).ToList();
        Assert.Equal(2, texts.Count);
        Assert.All(texts, t =>
        {
            Assert.Equal(anchor, (string?)t.Attribute("text-anchor"));
            Assert.Equal(x, Num(t, "x"));
        });
        Assert.True(g.Elements("tspan").Count() >= 2);
        Assert.All(g.Elements("tspan"), t => Assert.Equal(x, Num(t, "x")));
    }

    // ── Culture ──────────────────────────────────────────────────────────────

    private static readonly double[] Half = { 12.5, 1.5 };

    public static TheoryData<string> CultureSeries => new()
    {
        "Line", "Column", "Bar", "StackedColumn", "StackedBar", "Pie", "Funnel", "Treemap", "Radar", "Gauge",
        "DataRing", "Bubble", "Heatmap", "ColumnRange", "Dumbbell", "Gantt",
    };

    /// <summary>
    /// German numbers use a decimal comma. Coordinates and style values must not, so only texts are looked at.
    /// </summary>
    [Theory]
    [MemberData(nameof(CultureSeries))]
    public void EveryDrawnNumber_UsesTheChartCulture(string type)
    {
        foreach (bool interactive in new[] { false, true })
        {
            var chart = Chart().Culture("de-DE").ShowDataLabels();
            if (interactive) chart.AsInteractive();
            if (type.StartsWith("Stacked")) chart.StackNormal();
            var g = Render(chart.Series(s => _ = type switch
            {
                "Line" => s.AddLine("S", Half),
                "Column" or "StackedColumn" => s.AddColumn("S", Half),
                "Bar" or "StackedBar" => s.AddBar("S", Half),
                "Pie" => s.AddPie("S", Half),
                "Funnel" => s.AddFunnel("S", Half),
                "Treemap" => s.AddTreemap("S", Half),
                "Radar" => s.AddRadar("S", new[] { 12.5, 1.5, 2.5 }),
                "Gauge" => s.AddGauge("S", 12.5),
                "DataRing" => s.AddDataRing("S", 12.5),
                "Bubble" => s.AddBubble("S", new BubblePoint[] { new(1.5, 2.5, 3.5), new(4.5, 5, 1.5) }),
                "Heatmap" => s.AddHeatmap("S", new HeatmapPoint[] { new(0, 0, 1.5), new(1, 0, 2.5) }),
                "ColumnRange" => s.AddColumnRange("S", new RangePoint[] { new(1.5, 2.5) }),
                "Dumbbell" => s.AddDumbbell("S", new RangePoint[] { new(1.5, 2.5) }),
                _ => s.AddGantt("S", new[] { new GanttTask { Name = "T", Start = 1.5, End = 9 } }),
            }));

            var texts = g.Elements("text").Select(t => t.Value).ToList();
            Assert.Contains(texts, t => t.Any(char.IsDigit) && t.Contains(','));
            Assert.DoesNotContain(texts, t => System.Text.RegularExpressions.Regex.IsMatch(t, @"\d\.\d"));
        }
    }

    [Fact]
    public void DataLabelFormat_UsesTheChartCulture()
    {
        var g = Render(Chart().Culture("de-DE").Series(s => s.AddColumn("S", new[] { 1234.5 },
            c => c.Label(l => l.Show().Format("{value:N2} €")))));

        Assert.Equal("1.234,50 €", g.Texts("data-label").Single().Value);
    }

    // ── Width of non-Latin text ──────────────────────────────────────────────

    private const string Tokyo = "東京都千代田区丸の内"; // 10 full-width characters, one em each

    [Fact]
    public void Tooltip_IsWideEnoughForFullWidthText()
    {
        var g = Render(Chart().AsInteractive().Series(s => s.AddColumn(Tokyo + Tokyo, new double[] { 1, 2 })));

        var box = g.Elements("rect").First(r => (string?)r.Attribute("class") == "tooltip-bg");
        Assert.True(Num(box, "width") >= 20 * 12, $"Box is {Num(box, "width")}px wide for 240px of text.");
    }

    [Fact]
    public void BarCategories_InFullWidthText_StayOnTheCanvas()
    {
        var g = Render(Chart().XAxis("", Tokyo, Tokyo).Series(s => s.AddBar("S", new double[] { 1, 2 })));

        var label = g.Texts("axis-label").First(t => t.Value == Tokyo);
        Assert.True(Num(label, "x") - 10 * 12 >= 0, $"Label needs 120px but ends at x={Num(label, "x")}.");
    }

    [Fact]
    public void LegendItems_InFullWidthText_DoNotOverlap()
    {
        var g = Render(ChartBuilder.Create().Size(900, 400).AsStatic().XAxis("", "A").Series(s => s
            .AddLine(Tokyo, new double[] { 1 }).AddLine(Tokyo + "二", new double[] { 1 })));

        var items = g.Elements("text").Where(t => t.Value.StartsWith(Tokyo)).OrderBy(t => Num(t, "x")).ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(Num(items[0], "y"), Num(items[1], "y"));
        Assert.True(Num(items[1], "x") - Num(items[0], "x") >= 10 * 12);
    }

    [Fact]
    public void Title_InFullWidthText_Wraps()
    {
        string title = string.Concat(Enumerable.Repeat(Tokyo, 5)); // 50 em at 16px = 800px on a 600px canvas
        var g = Render(Chart().Title(title).Series(s => s.AddLine("S", new double[] { 1, 2 })));

        var lines = g.Elements("tspan").Select(t => t.Value).ToList();
        Assert.Equal(title, string.Concat(lines));
        Assert.All(lines, l => Assert.True(l.Length * 16 <= 600 - 2 * 32, $"A line of {l.Length} characters is too long."));
    }

    [Fact]
    public void DataLabelBackground_CoversFullWidthText()
    {
        var g = Render(Chart().Series(s => s.AddColumn("S", new double[] { 1, 2 },
            c => c.Label(l => l.Show().Format(Tokyo).Background("#eeeeee")))));

        Assert.True(g.Elements("rect").Where(r => (string?)r.Attribute("fill") == "#eeeeee").All(r => Num(r, "width") >= 10 * 11));
        Assert.Contains(g.Elements("rect"), r => (string?)r.Attribute("fill") == "#eeeeee");
    }

    /// <summary>Marks that combine with the letter before them take no room of their own.</summary>
    [Fact]
    public void CombiningMarks_AddNoWidth()
    {
        double Width(string name) => Num(Render(Chart().AsInteractive().Series(s => s.AddColumn(name, new double[] { 1, 2 })))
            .Elements("rect").First(r => (string?)r.Attribute("class") == "tooltip-bg"), "width");

        Assert.Equal(Width("eeeeeeeeeeeeeeeeeeee"), Width(string.Concat(Enumerable.Repeat("e\u0301", 20))));
    }
}
