using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>
/// Compares each chart type with a checked-in picture in <c>Golden/</c>, so that no change to a
/// chart's looks goes unnoticed. After an intended change, run the tests once with the environment
/// variable <c>UPDATE_GOLDEN=1</c>, look at the new pictures, and commit them.
/// </summary>
public class GoldenTests
{
    private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun" };
    private static readonly double?[] North = { 42, 55, 38, 71, 64, 80 };
    private static readonly double?[] South = { 30, 28, 45, 40, 58, 52 };
    private static readonly double?[] Swing = { 18, -12, 25, -30, 8, 40 };
    private static readonly RangePoint[] Ranges = { new(2, 9), new(4, 13), new(7, 18), new(10, 22), new(13, 25), new(16, 29) };
    private static readonly OhlcPoint[] Prices =
        { new(102, 110, 99, 108), new(108, 112, 104, 105), new(105, 107, 96, 98), new(98, 109, 97, 107), new(107, 118, 106, 116), new(116, 119, 111, 113) };

    private static readonly Dictionary<string, Func<ChartBuilder, ChartBuilder>> Charts = new()
    {
        ["line"] = c => c.Series(s => s.AddLine("North", North).AddLine("South", South)),
        ["line-gaps"] = c => c.Series(s => s.AddLine("North", new double?[] { 42, 55, null, 71, 64, 80 })),
        ["line-log"] = c => c.YAxisLogarithmic().Series(s => s.AddLine("Growth", new double?[] { 1, 12, 95, 800, 7000, 64000 })),
        ["spline"] = c => c.Series(s => s.AddSpline("North", North).AddSpline("South", South)),
        ["area"] = c => c.Series(s => s.AddArea("North", North)),
        ["area-stacked"] = c => c.StackNormal().Series(s => s.AddArea("North", North).AddArea("South", South)),
        ["column"] = c => c.ShowDataLabels().Series(s => s.AddColumn("North", North).AddColumn("South", South)),
        ["column-negative"] = c => c.ShowDataLabels().Series(s => s.AddColumn("Change", Swing)),
        ["column-stacked"] = c => c.ShowDataLabels().StackNormal().Series(s => s.AddColumn("North", North).AddColumn("South", South)),
        ["column-percent"] = c => c.StackPercent().Series(s => s.AddColumn("North", North).AddColumn("South", South)),
        ["column-inverted"] = c => c.YAxisInverted().Series(s => s.AddColumn("Depth", North)),
        ["secondary-axis"] = c => c.YAxis2(y => { y.Title = "Share"; y.Min = 0; y.Max = 1; })
            .Series(s => s.AddColumn("Sales", North).AddLine("Share", new double?[] { 0.2, 0.35, 0.3, 0.55, 0.6, 0.72 }, x => x.OnSecondaryAxis())),
        ["bar"] = c => c.ShowDataLabels().Series(s => s.AddBar("North", North).AddBar("South", South)),
        ["bar-stacked"] = c => c.ShowDataLabels().StackNormal().Series(s => s.AddBar("North", North).AddBar("South", South)),
        ["scatter"] = c => c.Series(s => s.AddScatter("North", North).AddScatter("South", South)),
        ["bubble"] = c => c.XAxis("").XAxisTickInterval(10).Series(s => s
            .AddBubble("A", new BubblePoint[] { new(10, 20, 5), new(25, 35, 12), new(40, 28, 30) })
            .AddBubble("B", new BubblePoint[] { new(15, 42, 18), new(33, 14, 9) })),
        ["waterfall"] = c => c.Series(s => s.AddWaterfall("Cash", new double?[] { 100, 45, -30, 20, -15, 0 })),
        ["pie"] = c => c.ShowDataLabels().Series(s => s.AddPie("Share", North)),
        ["funnel"] = c => c.ShowDataLabels().Series(s => s.AddFunnel("Leads", new double?[] { 1000, 720, 410, 260, 120, 45 })),
        ["treemap"] = c => c.Series(s => s.AddTreemap("Size", North)),
        ["radar"] = c => c.Series(s => s.AddRadar("North", North).AddRadar("South", South)),
        ["gauge"] = c => c.Series(s => s.AddGauge("Load", 67.5)),
        ["data-ring"] = c => c.Series(s => s.AddDataRing("Done", 73)),
        ["heatmap"] = c => c.Series(s => s.AddHeatmap("Visits",
            from row in Enumerable.Range(0, 3) from col in Enumerable.Range(0, 6) select new HeatmapPoint(col, row, (col + 1) * (row + 2)))),
        ["column-range"] = c => c.Series(s => s.AddColumnRange("Temperature", Ranges)),
        ["area-range"] = c => c.Series(s => s.AddAreaRange("Temperature", Ranges)),
        ["error-bar"] = c => c.Series(s => s.AddErrorBar("Spread", Ranges)),
        ["dumbbell"] = c => c.Series(s => s.AddDumbbell("Before/after", Ranges)),
        ["box-plot"] = c => c.Series(s => s.AddBoxPlot("Latency",
            Enumerable.Range(1, 6).Select(i => new BoxPlotPoint(i, i + 3, i + 5, i + 8, i + 14)))),
        ["candlestick"] = c => c.YAxis("", 90, 120).Series(s => s.AddCandlestick("Price", Prices)),
        ["ohlc"] = c => c.YAxis("", 90, 120).Series(s => s.AddOhlc("Price", Prices)),
        ["stream"] = c => c.Series(s => s.AddStream("North", North).AddStream("South", South)),
        ["gantt"] = c => c.Series(s => s.AddGantt("Plan", new[]
        {
            new GanttTask { Name = "Design", Start = 0, End = 4 }, new GanttTask { Name = "Build", Start = 3, End = 9 },
            new GanttTask { Name = "Test", Start = 8, End = 12 },
        })),
        ["sankey"] = c => c.Series(s => s.AddSankey("Flow",
            new[] { new SankeyNode { Name = "Coal" }, new SankeyNode { Name = "Solar" }, new SankeyNode { Name = "Grid" }, new SankeyNode { Name = "Homes" } },
            new[] { new SankeyLink { From = 0, To = 2, Value = 30 }, new SankeyLink { From = 1, To = 2, Value = 20 }, new SankeyLink { From = 2, To = 3, Value = 45 } })),
        ["parliament"] = c => c.Series(s => s.AddParliament("House", new[]
        {
            new ParliamentGroup("Left", "#C0392B", 42), new ParliamentGroup("Centre", "#F1C40F", 27), new ParliamentGroup("Right", "#2980B9", 51),
        })),
        ["annotations"] = c => c.Annotations(a => a.LabelAbove(3, 71, "Peak").Line(0, 50, 5, 50)).Series(s => s.AddLine("North", North)),
        ["data-table"] = c => c.ShowDataTable().Series(s => s.AddColumn("North", North).AddLine("Rate", new double?[] { 0.04, 0.125, null, 1234.5, 2, 3 })),
    };

    public static IEnumerable<object[]> Names => Charts.Keys.Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(Names))]
    public void Chart_LooksLikeItsPicture(string name)
    {
        string actual = Normalize(Charts[name](ChartBuilder.Create().Size(560, 340).AsStatic().HideCredits()
            .Title(name).XAxis("", Months)).RenderToSvg());
        SvgAssert.WellFormed(actual);

        string file = Path.Combine(GoldenFolder(), name + ".svg");
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(GoldenFolder());
            File.WriteAllText(file, actual);
            return;
        }

        Assert.True(File.Exists(file), $"No picture for '{name}'. Run once with UPDATE_GOLDEN=1.");
        string[] expectedLines = Normalize(File.ReadAllText(file)).Split('\n'), actualLines = actual.Split('\n');
        for (int i = 0; i < Math.Max(expectedLines.Length, actualLines.Length); i++)
        {
            string expected = i < expectedLines.Length ? expectedLines[i] : "(end)";
            string got = i < actualLines.Length ? actualLines[i] : "(end)";
            Assert.True(expected == got,
                $"'{name}' differs from Golden/{name}.svg at line {i + 1}.\nExpected: {expected}\nActual:   {got}\n" +
                "If the change is intended, run with UPDATE_GOLDEN=1 and check the new picture.");
        }
    }

    [Fact]
    public void EveryPicture_BelongsToAChart()
    {
        var files = Directory.GetFiles(GoldenFolder(), "*.svg").Select(Path.GetFileNameWithoutExtension);
        Assert.Equal(Charts.Keys.OrderBy(k => k, StringComparer.Ordinal), files.OrderBy(k => k, StringComparer.Ordinal));
    }

    /// <summary>Ids count up with every render in the process, and line endings depend on the platform.</summary>
    private static string Normalize(string svg) => Regex.Replace(svg, @"pc-\d+", "pc-0").Replace("\r\n", "\n");

    private static string GoldenFolder([CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "Golden");
}
