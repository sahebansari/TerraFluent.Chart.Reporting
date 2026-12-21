using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>
/// Clicks, shared and synchronised tooltips, drill-down and screen-reader labels all read the
/// attributes of a point's hover group, so a chart type without them silently loses those features.
/// </summary>
public class InteractiveTests
{
    private static ChartBuilder Chart(params string[] categories) =>
        ChartBuilder.Create().Size(700, 420).AsInteractive().XAxis("", categories);

    private static List<XElement> Points(string svg)
    {
        SvgAssert.WellFormed(svg);
        return SvgGeometry.Parse(svg).Elements("g")
            .Where(g => (string?)g.Attribute("class") == "data-point").ToList();
    }

    private static string Attr(XElement e, string name) =>
        (string?)e.Attribute(name) ?? throw new Xunit.Sdk.XunitException($"{name} is missing on {e.Attributes().Count()}-attribute point.");

    // ── Point metadata ───────────────────────────────────────────────────────

    private sealed record Expected(int Index, double Value, string Category);

    private static readonly double?[] Gapped = { 1234.5, null, 0.04 };
    private static readonly Expected[] GappedPoints = { new(0, 1234.5, "A"), new(2, 0.04, "C") };
    private static readonly RangePoint[] Ranges = { new(10, 60.25), new(0.5, 2) };
    private static readonly OhlcPoint[] Candles = { new(10, 20, 5, 15.25), new(15, 18, 1, 2) };

    /// <summary>One entry per chart type (or variant) that shows a tooltip per point.</summary>
    private static readonly Dictionary<string, (Action<ChartSeriesBuilder> Add, Stacking Stacking, Expected[] Points)> Cases = new()
    {
        ["Line"]             = (s => s.AddLine("S", Gapped),    Stacking.None,    GappedPoints),
        ["Spline"]           = (s => s.AddSpline("S", Gapped),  Stacking.None,    GappedPoints),
        ["Area"]             = (s => s.AddArea("S", Gapped),    Stacking.None,    GappedPoints),
        ["StackedArea"]      = (s => s.AddArea("S", Gapped),    Stacking.Normal,  GappedPoints),
        ["Column"]           = (s => s.AddColumn("S", Gapped),  Stacking.None,    GappedPoints),
        ["StackedColumn"]    = (s => s.AddColumn("S", Gapped),  Stacking.Normal,  GappedPoints),
        ["PercentColumn"]    = (s => s.AddColumn("S", Gapped),  Stacking.Percent, GappedPoints),
        ["Bar"]              = (s => s.AddBar("S", Gapped),     Stacking.None,    GappedPoints),
        ["StackedBar"]       = (s => s.AddBar("S", Gapped),     Stacking.Normal,  GappedPoints),
        ["Scatter"]          = (s => s.AddScatter("S", Gapped), Stacking.None,    GappedPoints),
        ["Waterfall"]        = (s => s.AddWaterfall("S", Gapped), Stacking.None,  GappedPoints),
        ["Pie"]              = (s => s.AddPie("S", Gapped),     Stacking.None,    GappedPoints),
        ["Funnel"]           = (s => s.AddFunnel("S", Gapped),  Stacking.None,    GappedPoints),
        ["Treemap"]          = (s => s.AddTreemap("S", new double[] { 200, 1234.5 }), Stacking.None, new Expected[] { new(0, 200, "A"), new(1, 1234.5, "B") }),
        ["Radar"]            = (s => s.AddRadar("S", Gapped),   Stacking.None,    GappedPoints),
        ["Gauge"]            = (s => s.AddGauge("S", 42.75),    Stacking.None,    new Expected[] { new(0, 42.75, "") }),
        ["DataRing"]         = (s => s.AddDataRing("S", 42.75), Stacking.None,    new Expected[] { new(0, 42.75, "") }),
        ["Bubble"]           = (s => s.AddBubble("S", new BubblePoint[] { new(1, 2, 3.25), new(4.5, 5, 1) }), Stacking.None, new Expected[] { new(0, 3.25, "1"), new(1, 1, "4.5") }),
        ["ColumnRange"]      = (s => s.AddColumnRange("S", Ranges), Stacking.None, new Expected[] { new(0, 60.25, "A"), new(1, 2, "B") }),
        ["AreaRange"]        = (s => s.AddAreaRange("S", Ranges),   Stacking.None, new Expected[] { new(0, 60.25, "A"), new(1, 2, "B") }),
        ["ErrorBar"]         = (s => s.AddErrorBar("S", Ranges),    Stacking.None, new Expected[] { new(0, 60.25, "A"), new(1, 2, "B") }),
        ["Dumbbell"]         = (s => s.AddDumbbell("S", Ranges),    Stacking.None, new Expected[] { new(0, 60.25, "A"), new(1, 2, "B") }),
        ["BoxPlot"]          = (s => s.AddBoxPlot("S", new BoxPlotPoint[] { new(1, 2, 3.25, 4, 5) }), Stacking.None, new Expected[] { new(0, 3.25, "A") }),
        ["Candlestick"]      = (s => s.AddCandlestick("S", Candles), Stacking.None, new Expected[] { new(0, 15.25, "A"), new(1, 2, "B") }),
        ["Ohlc"]             = (s => s.AddOhlc("S", Candles),        Stacking.None, new Expected[] { new(0, 15.25, "A"), new(1, 2, "B") }),
        ["Gantt"]            = (s => s.AddGantt("S", new[] { new GanttTask { Name = "Design", Start = 1, End = 3.5 } }), Stacking.None, new Expected[] { new(0, 2.5, "Design") }),
    };

    public static IEnumerable<object[]> CaseNames => Cases.Keys.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void EveryPoint_CarriesItsMetadata(string name) => AssertMetadata(name, tooltips: true);

    /// <summary>Clicking and drill-down are not tooltip features and must survive switching tooltips off.</summary>
    [Theory]
    [MemberData(nameof(CaseNames))]
    public void WithTooltipsOff_PointsAreStillThere(string name) => AssertMetadata(name, tooltips: false);

    private static void AssertMetadata(string name, bool tooltips)
    {
        var c = Cases[name];
        var chart = Chart("A", "B", "C");
        if (c.Stacking == Stacking.Normal) chart.StackNormal();
        if (c.Stacking == Stacking.Percent) chart.StackPercent();
        var points = Points(chart.Tooltip(t => { if (!tooltips) t.Disable(); })
            .Series(s => c.Add(s)).RenderToSvg());

        Assert.Equal(c.Points, points
            .Select(p => new Expected(int.Parse(Attr(p, "data-di")),
                double.Parse(Attr(p, "data-raw"), CultureInfo.InvariantCulture), Attr(p, "data-xlabel")))
            .OrderBy(p => p.Index));
        Assert.All(points, p =>
        {
            Assert.Equal("S", Attr(p, "data-name"));
            Assert.NotEqual("", Attr(p, "data-color"));
            Assert.NotEqual("", Attr(p, "data-val"));
            Assert.InRange(Num(p, "data-ax"), 0, 700);
            Assert.InRange(Num(p, "data-ay"), -30, 420);
        });
    }

    /// <summary>A point that cannot be drawn leaves its slot empty instead of pulling later ones forward.</summary>
    [Theory]
    [InlineData("ColumnRange")]
    [InlineData("AreaRange")]
    [InlineData("ErrorBar")]
    [InlineData("Dumbbell")]
    [InlineData("BoxPlot")]
    [InlineData("Candlestick")]
    [InlineData("Ohlc")]
    public void NonFinitePoint_LeavesLaterPointsInTheirCategory(string type)
    {
        const double NaN = double.NaN;
        var ranges = new RangePoint[] { new(1, 2), new(NaN, 2), new(3, 4) };
        var candles = new OhlcPoint[] { new(1, 4, 0.5, 2), new(1, NaN, 0, 2), new(2, 5, 1, 3) };
        string svg = Chart("A", "B", "C").Series(s => _ = type switch
        {
            "ColumnRange" => s.AddColumnRange("S", ranges),
            "AreaRange" => s.AddAreaRange("S", ranges),
            "ErrorBar" => s.AddErrorBar("S", ranges),
            "Dumbbell" => s.AddDumbbell("S", ranges),
            "BoxPlot" => s.AddBoxPlot("S", new BoxPlotPoint[] { new(1, 2, 3, 4, 5), new(1, 2, NaN, 4, 5), new(2, 3, 4, 5, 6) }),
            "Candlestick" => s.AddCandlestick("S", candles),
            _ => s.AddOhlc("S", candles),
        }).RenderToSvg();

        Assert.DoesNotContain("NaN", svg);
        var points = Points(svg);
        Assert.Equal(new[] { "0:A", "2:C" }, points.Select(p => Attr(p, "data-di") + ":" + Attr(p, "data-xlabel")));
        double slot = SvgGeometry.Parse(svg).Plot.Width / 3;
        SamePixel(Num(points[0], "data-ax") + 2 * slot, Num(points[1], "data-ax"));
    }

    [Fact]
    public void ClickHandler_ReadsTheUnroundedValue()
    {
        string svg = Chart("A").OnPointClick("handler").Series(s => s.AddColumn("S", new[] { 1234567.891 })).RenderToSvg();

        Assert.Equal("1234567.891", Attr(Points(svg).Single(), "data-raw"));
        Assert.Contains("parseFloat(el.getAttribute('data-raw')", svg);
    }

    // ── What the tooltip says ────────────────────────────────────────────────

    private static string TooltipText(XElement point) =>
        point.Descendants().First(t => (string?)t.Attribute("class") == "tooltip-text").Value;

    [Fact]
    public void SharedTooltip_ShowsTheSameTextAsTheTooltip()
    {
        var p = Points(Chart("A").Tooltip(t => t.ValueDecimals(2).ValuePrefix("$").ValueSuffix(" USD"))
            .Series(s => s.AddColumn("S", new[] { 1234.5 })).RenderToSvg()).Single();

        Assert.Equal("S: $1234.50 USD", TooltipText(p));
        Assert.Equal("$1234.50 USD", Attr(p, "data-val"));
    }

    [Theory]
    [InlineData("ColumnRange", "S: 10\u201360.25")]
    [InlineData("AreaRange", "S: 10\u201360.25")]
    [InlineData("Dumbbell", "S: 10\u201360.25")]
    [InlineData("ErrorBar", "S: 10\u201360.25")]
    [InlineData("Gantt", "Design: 1\u20133.5")]
    public void RangeTooltip_ShowsTheRangeAndNothingElse(string name, string expected)
    {
        var points = Points(Chart("A", "B").Series(s => Cases[name].Add(s)).RenderToSvg());

        Assert.Equal(expected, TooltipText(points[0]));
    }

    // ── Strings inside the script ────────────────────────────────────────────

    /// <summary>Breaks out of quotes, of the CDATA section and of an inline HTML script element.</summary>
    private const string Nasty = "O'Brien \"&\" \\ <b>\n]]></script>\u2028";

    private static T ScriptValue<T>(string svg, string variable)
    {
        SvgAssert.WellFormed(svg);
        var scripts = SvgGeometry.Parse(svg).Elements("script").ToList();
        Assert.Equal(scripts.Count, Regex.Matches(svg, "</script>").Count);
        string script = string.Concat(scripts.Select(s => s.Value));
        var m = Regex.Match(script, $@"var {variable}\s*= (.*);\r?\n");
        Assert.True(m.Success, $"var {variable} not found.");
        return JsonSerializer.Deserialize<T>(m.Groups[1].Value)!;
    }

    [Fact]
    public void Drilldown_FindsSeriesWithAnyName()
    {
        var child = ChartBuilder.Create().Series(s => s.AddLine("c", new double[] { 1, 2 })).Build();
        string svg = Chart("A", "B").Series(s => s.AddColumn(Nasty, new double[] { 1, 2 },
            c => c.WithDrilldown(child).WithDrilldown(1, child))).RenderToSvg();

        // The child chart brings a script of its own; the map is the parent's.
        string script = string.Concat(SvgGeometry.Parse(svg).Elements("script").Select(s => s.Value));
        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(
            Regex.Match(script, @"var ddMap = (.*);\r?\n").Groups[1].Value)!;
        string name = Attr(Points(svg).First(p => (string?)p.Attribute("data-color") != null), "data-name");
        Assert.EndsWith("-dd-0", map[Nasty]);
        Assert.EndsWith("-dd-0-1", map[Nasty + ":1"]);
        Assert.StartsWith("O'Brien \"&\" \\ <b>", name);
    }

    [Fact]
    public void SyncGroup_KeepsAnyName()
    {
        string svg = Chart("A").SyncGroup(Nasty).Series(s => s.AddLine("S", new double[] { 1 })).RenderToSvg();

        Assert.Equal(Nasty, ScriptValue<string>(svg, "groupId"));
    }

    [Fact]
    public void TooltipColours_KeepAnyText()
    {
        string svg = Chart("A").Tooltip(t => t.EnableShared().BackgroundColor(Nasty).TextColor(Nasty))
            .Series(s => s.AddLine("S", new double[] { 1 })).RenderToSvg();

        Assert.Equal(Nasty, ScriptValue<string>(svg, "bgColor"));
        Assert.Equal(Nasty, ScriptValue<string>(svg, "txtColor"));
    }

    [Fact]
    public void ParliamentTooltip_KeepsAnyText()
    {
        string svg = Chart().Tooltip(t => t.Format(Nasty).PointFormat("{value} " + Nasty)
                .BackgroundColor(Nasty).TextColor(Nasty).FontFamily(Nasty).Border(Nasty, 2))
            .Series(s => s.AddParliament("House", new[] { new ParliamentGroup("Left", "#C0392B", 9) })).RenderToSvg();

        Assert.Equal(Nasty, ScriptValue<string>(svg, "line1Fmt"));
        Assert.Equal("{value} " + Nasty, ScriptValue<string>(svg, "line2Fmt"));
        Assert.Equal(Nasty, ScriptValue<string>(svg, "bgColor"));
        Assert.Equal(Nasty, ScriptValue<string>(svg, "txtColor"));
        Assert.Equal(Nasty, ScriptValue<string>(svg, "fontFamily"));
        Assert.Equal(Nasty, ScriptValue<string>(svg, "borderColor"));
    }

    [Fact]
    public void RangeSelector_KeepsAnyCategoryName()
    {
        string svg = Chart(Nasty, "B").RangeSelector(r => r.Enabled = true)
            .Series(s => s.AddLine("S", new double[] { 1, 2 })).RenderToSvg();

        Assert.Equal(new[] { Nasty, "B" }, ScriptValue<string[]>(svg, "cats"));
    }

    // ── Range selector: the redrawn line must land where the server drew it ──

    private sealed record SelectorSeries(string id, double?[] y);

    [Theory]
    [InlineData("plain")]
    [InlineData("small")]
    [InlineData("log")]
    [InlineData("inverted")]
    [InlineData("secondary")]
    public void RangeSelector_RedrawsOnTheSameScale(string axis)
    {
        double?[] data = axis == "small" ? new double?[] { 0.012, 0.031, 0.044 } : new double?[] { 12, 310, 95 };
        ChartBuilder Build() => Chart("A", "B", "C").HideLegend().DisableAnimation()
            .YAxis(y => { if (axis == "log") y.Type = AxisType.Logarithmic; if (axis == "inverted") y.Inverted = true; })
            .Series(s => s.AddLine("S", data, c => { if (axis == "secondary") c.OnSecondaryAxis(); }));

        var chart = axis == "secondary" ? Build().YAxis2(y => { y.Min = 0; y.Max = 1000; }) : Build();
        string svg = chart.RangeSelector(r => r.Enabled = true).RenderToSvg();

        var emitted = ScriptValue<SelectorSeries[]>(svg, "seriesData").Single();
        var drawn = SvgGeometry.Parse(svg).Elements("path").Single(p => (string?)p.Attribute("id") == emitted.id);
        var ys = Regex.Matches((string)drawn.Attribute("d")!, @",(-?[\d.]+)")
            .Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(3, ys.Count);
        for (int i = 0; i < 3; i++) SamePixel(ys[i], emitted.y[i]!.Value, $"point {i}");
    }

    [Theory]
    [InlineData(0.25, 0.75, 0.5)]
    [InlineData(0.04, 0.08, 0.04)]
    public void RangeSelector_StartsAtTheRequestedWindow(double start, double end, double width)
    {
        string svg = Chart("A", "B", "C").RangeSelector(r => { r.Enabled = true; r.InitialStart = start; r.InitialEnd = end; })
            .Series(s => s.AddLine("S", new double[] { 1, 2, 3 })).RenderToSvg();

        double Factor(string v) => double.Parse(Regex.Match(svg, $@"var {v}\s*= (\S+) \* ow;").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Equal(start, Factor("selL"), 6);
        Assert.Equal(width, Factor("selW"), 6);
    }

    [Theory]
    [InlineData(GapPolicy.Break, false)]
    [InlineData(GapPolicy.Connect, false)]
    [InlineData(GapPolicy.Zero, true)]
    public void RangeSelector_FollowsTheGapPolicy(GapPolicy policy, bool gapHasPosition)
    {
        string svg = Chart("A", "B", "C").RangeSelector(r => r.Enabled = true).YAxis("", 0, 10)
            .Series(s => s.AddLine("S", new double?[] { 5, null, 5 }, c => c.NullGap(policy))).RenderToSvg();

        var y = ScriptValue<SelectorSeries[]>(svg, "seriesData").Single().y;
        Assert.Equal(gapHasPosition, y[1].HasValue);
        Assert.Contains($"\"connect\":{(policy == GapPolicy.Connect ? "true" : "false")}", svg);
    }

    /// <summary>The script redraws the whole line into one path, so it has to know the others.</summary>
    [Fact]
    public void RangeSelector_MarksThePiecesOfABrokenLine()
    {
        string svg = Chart("A", "B", "C", "D", "E").RangeSelector(r => r.Enabled = true)
            .Series(s => s.AddLine("S", new double?[] { 1, 2, null, 3, 4 })).RenderToSvg();

        string id = ScriptValue<SelectorSeries[]>(svg, "seriesData").Single().id;
        var paths = SvgGeometry.Parse(svg).Elements("path").ToList();
        Assert.Single(paths, p => (string?)p.Attribute("id") == id);
        Assert.Single(paths, p => (string?)p.Attribute("data-rs-rest") == id);
    }
}
