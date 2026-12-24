using System.Text.RegularExpressions;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>A fixed id makes the output repeatable, which caching and comparing depend on.</summary>
public class ChartIdTests
{
    private static ChartBuilder Everything(string id)
    {
        ChartOptions Child(string name) => ChartBuilder.Create().Size(500, 300).AsInteractive().Title(name)
            .Series(s => s.AddColumn("c", new double[] { 1, 2 })).Build();
        return ChartBuilder.Create().Id(id).Size(700, 420).AsInteractive().Title("Sales")
            .Theme(ChartTheme.Dark).ShowExportMenu().ShowDataTable().RangeSelector(r => r.Enabled = true)
            .XAxis("", "A", "B", "C")
            .Series(s => s
                .AddLine("L", new double[] { 1, 2, 3 }, c => c.WithDrilldown(Child("one")).WithDrilldown(1, Child("two")))
                .AddArea("A", new double[] { 3, 2, 1 })
                .AddColumn("C", new double[] { 2, 2, 2 }));
    }

    [Fact]
    public void SameId_GivesTheSameTextEveryTime()
    {
        string first = Everything("sales").RenderToSvg();
        ChartBuilder.Create().Series(s => s.AddLine("other", new double[] { 1 })).RenderToSvg();

        Assert.Equal(first, Everything("sales").RenderToSvg());
    }

    [Fact]
    public void Id_IsOnTheRootAndPrefixesEveryOther()
    {
        string svg = Everything("sales").RenderToSvg();

        Assert.StartsWith("<svg id=\"sales\"", svg);
        var ids = Regex.Matches(svg, "\\bid=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.All(ids, id => Assert.Matches("^(sales($|-)|shared-tooltip)", id));
        Assert.DoesNotContain("pc-", svg);
    }

    [Fact]
    public void Ids_AreUniqueWithinAChart()
    {
        string svg = Everything("sales").RenderToSvg();

        var twice = Regex.Matches(svg, "<[^>]*\\bid=\"([^\"]+)\"").Select(m => m.Groups[1].Value)
            .GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.Empty(twice);
    }

    [Fact]
    public void Parliament_IsRepeatable()
    {
        string Svg() => ChartBuilder.Create().Id("house").AsInteractive()
            .Series(s => s.AddParliament("H", new[] { new ParliamentGroup("A", "#f00", 5), new ParliamentGroup("B", "#00f", 4) }))
            .RenderToSvg();

        Assert.Equal(Svg(), Svg());
    }

    [Fact]
    public void WithoutId_ChartsStillGetDifferentIds()
    {
        var chart = ChartBuilder.Create().Series(s => s.AddLine("L", new double[] { 1, 2 }));

        Assert.NotEqual(chart.RenderToSvg(), chart.RenderToSvg());
    }

    [Theory]
    [InlineData("sales")]
    [InlineData("_a")]
    [InlineData("Sales-2026_q1")]
    public void ValidIds_AreAccepted(string id) =>
        Assert.Contains($"id=\"{id}\"", ChartBuilder.Create().Id(id).Series(s => s.AddLine("L", new double[] { 1 })).RenderToSvg());

    /// <summary>The id is used in CSS selectors, script strings and url(#…), so anything else could break out.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("1st")]
    [InlineData("-a")]
    [InlineData("two words")]
    [InlineData("a.b")]
    [InlineData("a'b")]
    [InlineData("a\"><script>")]
    [InlineData("größe")]
    [InlineData("a\n")]
    public void OtherIds_AreRejected(string id)
    {
        Assert.Throws<ArgumentException>(() => ChartBuilder.Create().Id(id));
        Assert.Throws<ArgumentException>(() => new ChartOptions { Id = id });
    }

    [Fact]
    public void NullId_MeansAutomatic()
    {
        Assert.Throws<ArgumentNullException>(() => ChartBuilder.Create().Id(null!));
        Assert.Null(new ChartOptions { Id = null }.Id);
    }

#if LIBRARY_NET6_OR_GREATER
    [Fact]
    public void Json_CannotSmuggleInAnotherId() =>
        Assert.ThrowsAny<Exception>(() => ChartBuilder.FromJson("{\"Id\":\"a' onload='x\"}"));
#endif
}
