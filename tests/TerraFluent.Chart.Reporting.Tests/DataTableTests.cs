using System.Xml.Linq;
using TerraFluent.Chart.Reporting.Builder;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>The table under the chart exists to be read precisely, so it must state every value as given.</summary>
public class DataTableTests
{
    private static ChartBuilder Chart() =>
        ChartBuilder.Create().Size(700, 400).AsStatic().HideLegend().HideCredits().ShowDataTable();

    /// <summary>Texts of the table, top to bottom and left to right, starting at its header band.</summary>
    private static List<string[]> Rows(string svg)
    {
        SvgAssert.WellFormed(svg);
        var g = SvgGeometry.Parse(svg);
        double top = HeaderTop(g);
        return g.Elements("text").Where(t => Num(t, "y") > top)
            .GroupBy(t => Num(t, "y")).OrderBy(r => r.Key)
            .Select(r => r.OrderBy(t => Num(t, "x")).Select(t => t.Value).ToArray()).ToList();
    }

    private static double HeaderTop(SvgGeometry g) =>
        Num(g.Elements("rect").Single(IsHeaderBand), "y");

    private static bool IsHeaderBand(XElement r) =>
        (string?)r.Attribute("fill") == "rgba(128,128,128,0.12)" && (string?)r.Attribute("x") == "0";

    // ── Values ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0.04, "0.04")]
    [InlineData(12.345, "12.345")]
    [InlineData(100, "100")]
    [InlineData(1234567.89, "1234567.89")]
    [InlineData(-0.002, "-0.002")]
    [InlineData(0.1 + 0.2, "0.3")]
    public void Values_AreNotRounded(double value, string expected)
    {
        var rows = Rows(Chart().XAxis("", "A").Series(s => s.AddColumn("S", new[] { value })).RenderToSvg());

        Assert.Equal(new[] { "A", expected }, rows[1]);
    }

    [Fact]
    public void Values_UseTheChartCulture()
    {
        var rows = Rows(Chart().Culture("de-DE").XAxis("", "A")
            .Series(s => s.AddColumn("S", new[] { 12.5 })).RenderToSvg());

        Assert.Equal("12,5", rows[1][1]);
    }

    [Fact]
    public void Values_UseTheSeriesDataLabelFormat()
    {
        var rows = Rows(Chart().XAxis("", "A")
            .Series(s => s.AddColumn("Price", new[] { 1234.5 }, x => x.Label(l => l.Format("${value:N2}")))
                          .AddLine("Share", new[] { 1234.5 }, x => x.Label(l => l.Format("{value}%")))).RenderToSvg());

        Assert.Equal(new[] { "A", "$1,234.50", "1234.5%" }, rows[1]);
    }

    // ── Rows ─────────────────────────────────────────────────────────────────

    [Fact]
    public void MoreRowsThanFit_SaysHowManyAreMissing()
    {
        var svg = Chart().XAxis("", Enumerable.Range(1, 50).Select(i => "c" + i).ToArray())
            .Series(s => s.AddLine("S", Enumerable.Range(1, 50).Select(i => (double)i))).RenderToSvg();
        var rows = Rows(svg);

        Assert.Equal(new[] { "c30", "30" }, rows[30]);
        Assert.Equal(new[] { "Showing 30 of 50 rows" }, rows[31]);
        Assert.Equal(32, rows.Count);
        var g = SvgGeometry.Parse(svg);
        Assert.True(g.Elements("text").Max(t => Num(t, "y")) < g.Height);
    }

    [Fact]
    public void AllRowsShown_HasNoNotice()
    {
        var rows = Rows(Chart().XAxis("", Enumerable.Range(1, 30).Select(i => "c" + i).ToArray())
            .Series(s => s.AddLine("S", Enumerable.Range(1, 30).Select(i => (double)i))).RenderToSvg());

        Assert.Equal(31, rows.Count);
    }

    [Fact]
    public void WithoutCategories_ListsTheLongestSeries()
    {
        var rows = Rows(Chart().Series(s => s
            .AddLine("Short", new double[] { 1, 2 })
            .AddLine("Long", new double[] { 1, 2, 3, 4 })).RenderToSvg());

        Assert.Equal(5, rows.Count);
        Assert.Equal(new[] { "3", "\u2014", "4" }, rows[4]);
    }

    // ── Layout ───────────────────────────────────────────────────────────────

    [Fact]
    public void NothingToList_LeavesNoBlankStrip()
    {
        string Render(bool table)
        {
            var c = ChartBuilder.Create().Size(500, 400).AsStatic().XAxis("", "A", "B")
                .Series(s => s.AddPie("P", new double[] { 1, 2 }));
            return (table ? c.ShowDataTable() : c).RenderToSvg();
        }

        Assert.Equal(SvgGeometry.Parse(Render(false)).Height, SvgGeometry.Parse(Render(true)).Height);
    }

    [Fact]
    public void WithRangeSelector_TableAndStripDoNotOverlap()
    {
        var g = SvgGeometry.Parse(Chart().AsInteractive().XAxis("", "A", "B", "C").RangeSelector(r => r.Enabled = true)
            .Series(s => s.AddLine("S", new double[] { 1, 2, 3 })).RenderToSvg());

        var strip = g.Elements("rect").Single(r => (string?)r.Attribute("class") == "tf-rs-bg");
        double stripBottom = Num(strip, "y") + Num(strip, "height");
        double tableBottom = g.Elements("rect").Where(IsHeaderBand).Max(r => Num(r, "y")) + 4 * 20;
        Assert.True(tableBottom <= Num(strip, "y") || stripBottom <= HeaderTop(g),
            $"Strip spans {Num(strip, "y")}-{stripBottom}, table {HeaderTop(g)}-{tableBottom}.");
    }
}
