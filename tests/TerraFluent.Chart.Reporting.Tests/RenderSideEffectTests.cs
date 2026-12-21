using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;
using TerraFluent.Chart.Reporting.Rendering;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Rendering reads the options it is given; what the caller holds afterwards is what they passed in.</summary>
public class RenderSideEffectTests
{
    [Fact]
    public void NonFiniteValues_StayInTheCallersOptions()
    {
        var options = new ChartOptions { RenderMode = SvgMode.Static };
        options.Series.Add(new Series { Name = "S", Data = { 1, double.NaN, double.PositiveInfinity, 4 } });
        options.Series.Add(new Series { Name = "R", Type = ChartType.ColumnRange, RangeData = { new RangePoint(1, 2), new RangePoint(double.NaN, 2) } });
        options.YAxis.Max = double.PositiveInfinity;

        string svg = new SvgRenderer().Render(options);

        SvgAssert.WellFormed(svg);
        Assert.DoesNotContain("NaN", svg);
        Assert.Equal(new double?[] { 1, double.NaN, double.PositiveInfinity, 4 }, options.Series[0].Data);
        Assert.Equal(2, options.Series[1].RangeData.Count);
        Assert.Equal(double.PositiveInfinity, options.YAxis.Max);
    }

    [Fact]
    public void DrilldownChild_KeepsItsOwnSize()
    {
        var child = ChartBuilder.Create().Series(s => s.AddLine("c", new double[] { 1, 2 })).Build();
        int? width = child.Width;
        var parent = ChartBuilder.Create().Size(640, 360).Series(s => s.AddColumn("P", new double[] { 1, 2 })).Build();
        parent.Series[0].DrilldownChart = child;
        Assert.Null(width);

        new SvgRenderer().Render(parent);

        Assert.Equal(width, child.Width);
    }
}
