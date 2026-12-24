using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Series data of any numeric type, and series read straight from objects.</summary>
public class DataInputTests
{
    private static Series Only(Action<ChartSeriesBuilder> add) => ChartBuilder.Create().Series(add).GetOptions().Series.Single();

    private static readonly double?[] OneTwo = { 1, 2 };
    private static readonly double?[] OneGapTwo = { 1, null, 2 };

    // ── Number types ─────────────────────────────────────────────────────────

    [Fact]
    public void EveryNumberType_IsAccepted()
    {
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new[] { 1, 2 })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new[] { 1L, 2L })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new[] { 1m, 2m })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new[] { 1f, 2f })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new short[] { 1, 2 })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new byte[] { 1, 2 })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new ulong[] { 1, 2 })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new List<decimal> { 1, 2 })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", Enumerable.Range(1, 2))).Data);
    }

    [Fact]
    public void NullableNumbers_KeepTheirGaps()
    {
        Assert.Equal(OneGapTwo, Only(s => s.AddLine("s", new int?[] { 1, null, 2 })).Data);
        Assert.Equal(OneGapTwo, Only(s => s.AddLine("s", new long?[] { 1, null, 2 })).Data);
        Assert.Equal(OneGapTwo, Only(s => s.AddLine("s", new decimal?[] { 1, null, 2 })).Data);
        Assert.Equal(OneGapTwo, Only(s => s.AddLine("s", new float?[] { 1, null, 2 })).Data);
    }

    /// <summary>Calls that compiled before must still mean the same.</summary>
    [Fact]
    public void Doubles_StillWork()
    {
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", new double[] { 1, 2 })).Data);
        Assert.Equal(OneGapTwo, Only(s => s.AddLine("s", new double?[] { 1, null, 2 })).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", [1.0, 2.0])).Data);
        Assert.Equal(new double?[] { 1, 2.5 }, Only(s => s.AddLine("s", [1, 2.5])).Data);
        Assert.Equal(OneTwo, Only(s => s.AddLine("s", [1, 2])).Data);
    }

    public static IEnumerable<object[]> IntCalls => new (ChartType, Action<ChartSeriesBuilder>)[]
    {
        (ChartType.Line, s => s.AddLine("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Spline, s => s.AddSpline("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Area, s => s.AddArea("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Column, s => s.AddColumn("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Bar, s => s.AddBar("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Scatter, s => s.AddScatter("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Pie, s => s.AddPie("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Radar, s => s.AddRadar("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Funnel, s => s.AddFunnel("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Treemap, s => s.AddTreemap("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Stream, s => s.AddStream("s", new[] { 1, 2 }, c => c.Color("#123456"))),
        (ChartType.Waterfall, s => s.AddWaterfall("s", new[] { 1, 2 }, configure: c => c.Color("#123456"))),
        (ChartType.Line, s => s.Add("s", new[] { 1, 2 }, c => c.Color("#123456"))),
    }.Select(c => new object[] { c.Item1, c.Item2 });

    [Theory]
    [MemberData(nameof(IntCalls))]
    public void EverySeriesType_AcceptsThem(ChartType type, Action<ChartSeriesBuilder> add)
    {
        var s = Only(add);
        Assert.Equal((type, "s", "#123456"), (s.Type, s.Name, s.Color));
        Assert.Equal(OneTwo, s.Data);
    }

    [Fact]
    public void NullableDecimals_WorkForOtherTypesToo()
    {
        var data = new decimal?[] { 1, null, 2 };
        Assert.Equal(OneGapTwo, Only(s => s.AddColumn("s", data)).Data);
        Assert.Equal(OneGapTwo, Only(s => s.AddWaterfall("s", data, new[] { true, false, true })).Data);
        Assert.Equal(new[] { true, false, true }, Only(s => s.AddWaterfall("s", data, new[] { true, false, true })).WaterfallTotals);
    }

    [Fact]
    public void Trends_AcceptThem()
    {
        var data = new decimal[] { 1, 2, 3 };
        Assert.Equal(3, Only(s => s.AddLinearRegression("t", data)).Data[2]!.Value, 6);
        Assert.Equal(1.5, Only(s => s.AddMovingAverage("t", data, 2)).Data[1]!.Value, 6);
        Assert.Equal(1.5, Only(s => s.AddExponentialSmoothing("t", data, 0.5)).Data[1]!.Value, 6);
    }

    [Fact]
    public void Dates_AreRejectedWithAnExplanation()
    {
        var ex = Assert.Throws<ArgumentException>(() => Only(s => s.AddLine("s", new[] { new DateTime(2026, 1, 1) })));
        Assert.Contains("DateTime", ex.Message);
    }

    [Fact]
    public void NullData_IsRejected() =>
        Assert.Throws<ArgumentNullException>(() => Only(s => s.AddLine("s", (int[])null!)));

    // ── Objects ──────────────────────────────────────────────────────────────

    private sealed record Order(string Month, decimal Total, int Count, double? Rate);

    private static readonly Order[] Orders =
    {
        new("Jan", 120.5m, 3, 0.1), new("Feb", 90m, 2, null), new("Mar", 200m, 7, 0.3),
    };

    [Fact]
    public void Bind_ReadsCategoriesAndSeries()
    {
        var o = ChartBuilder.Create().Bind(Orders, b => b
            .Category(x => x.Month)
            .AddColumn("Total", x => x.Total, c => c.Color("#abc"))
            .AddLine("Count", x => x.Count)
            .AddLine("Rate", x => x.Rate)).GetOptions();

        Assert.Equal(new[] { "Jan", "Feb", "Mar" }, o.XAxis.Categories);
        Assert.Equal(new[] { "Total", "Count", "Rate" }, o.Series.Select(s => s.Name));
        Assert.Equal(new double?[] { 120.5, 90, 200 }, o.Series[0].Data);
        Assert.Equal("#abc", o.Series[0].Color);
        Assert.Equal(ChartType.Column, o.Series[0].Type);
        Assert.Equal(new double?[] { 3, 2, 7 }, o.Series[1].Data);
        Assert.Equal(new double?[] { 0.1, null, 0.3 }, o.Series[2].Data);
    }

    [Fact]
    public void Bind_DrawsTheSameAsTheLongForm()
    {
        string bound = ChartBuilder.Create().Id("c").Bind(Orders, b => b.Category(x => x.Month).AddColumn("Total", x => x.Total)).RenderToSvg();
        string plain = ChartBuilder.Create().Id("c").XAxis("", "Jan", "Feb", "Mar")
            .Series(s => s.AddColumn("Total", new[] { 120.5, 90, 200 })).RenderToSvg();

        Assert.Equal(plain.Replace(" x=\"\"", ""), bound);
    }

    [Fact]
    public void Bind_ReadsTheItemsOnce()
    {
        int reads = 0;
        IEnumerable<Order> Query() { reads++; foreach (var o in Orders) yield return o; }

        ChartBuilder.Create().Bind(Query(), b => b.Category(x => x.Month).AddLine("A", x => x.Total).AddLine("B", x => x.Count));

        Assert.Equal(1, reads);
    }

    [Fact]
    public void Bind_WorksForEverySeriesType()
    {
        var o = ChartBuilder.Create().AsBar().Bind(Orders, b => b
            .AddLine("s", x => x.Count).AddSpline("s", x => x.Count).AddArea("s", x => x.Count).AddColumn("s", x => x.Count)
            .AddBar("s", x => x.Count).AddScatter("s", x => x.Count).AddPie("s", x => x.Count).AddRadar("s", x => x.Count)
            .AddFunnel("s", x => x.Count).AddTreemap("s", x => x.Count).AddStream("s", x => x.Count)
            .AddWaterfall("s", x => x.Count).Add("s", x => x.Count)).GetOptions();

        Assert.Equal(new[]
        {
            ChartType.Line, ChartType.Spline, ChartType.Area, ChartType.Column, ChartType.Bar, ChartType.Scatter, ChartType.Pie,
            ChartType.Radar, ChartType.Funnel, ChartType.Treemap, ChartType.Stream, ChartType.Waterfall, ChartType.Bar,
        }, o.Series.Select(s => s.Type));
        Assert.All(o.Series, s => Assert.Equal(new double?[] { 3, 2, 7 }, s.Data));
    }

    [Fact]
    public void Bind_FollowsShowDataLabels() =>
        Assert.True(ChartBuilder.Create().ShowDataLabels().Bind(Orders, b => b.AddLine("A", x => x.Count))
            .GetOptions().Series[0].DataLabel.Enabled);

    [Fact]
    public void Bind_AddsToOtherSeries()
    {
        var o = ChartBuilder.Create().XAxis("Month", "a", "b", "c").Series(s => s.AddLine("Target", new[] { 1, 2, 3 }))
            .Bind(Orders, b => b.AddLine("A", x => x.Count)).GetOptions();

        Assert.Equal(new[] { "Target", "A" }, o.Series.Select(s => s.Name));
        Assert.Equal(new[] { "a", "b", "c" }, o.XAxis.Categories);   // untouched without Category()
    }

    [Fact]
    public void Bind_CategoryReplacesEarlierOnes_AndKeepsTheTitle()
    {
        var axis = ChartBuilder.Create().XAxis("Month", "old").Bind(Orders, b => b.Category(x => x.Month)).GetOptions().XAxis;

        Assert.Equal("Month", axis.Title);
        Assert.Equal(new[] { "Jan", "Feb", "Mar" }, axis.Categories);
    }

    [Fact]
    public void Bind_NullCategory_IsBlank() =>
        Assert.Equal(new[] { "" }, ChartBuilder.Create().Bind(new[] { (string?)null }, b => b.Category(x => x)).GetOptions().XAxis.Categories);

    [Fact]
    public void Bind_ChecksItsArguments()
    {
        var chart = ChartBuilder.Create();
        Assert.Throws<ArgumentNullException>(() => chart.Bind((Order[])null!, b => { }));
        Assert.Throws<ArgumentNullException>(() => chart.Bind(Orders, null!));
        Assert.Throws<ArgumentNullException>(() => chart.Bind(Orders, b => b.Category(null!)));
        Assert.Throws<ArgumentNullException>(() => chart.Bind(Orders, b => b.AddLine("A", (Func<Order, int>)null!)));
        Assert.Throws<ArgumentNullException>(() => chart.Bind(Orders, b => b.AddLine(null!, x => x.Count)));
    }
}
