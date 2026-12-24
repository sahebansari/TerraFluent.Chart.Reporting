using System.Text.RegularExpressions;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;
using Xunit;
using static TerraFluent.Chart.Reporting.Tests.SvgGeometry;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Time axes: points spaced by the time between them, labels at round calendar times.</summary>
public class TimeAxisTests
{
    private static DateTime Day(int year, int month = 1, int day = 1, int hour = 0, int minute = 0, int second = 0)
        => new(year, month, day, hour, minute, second);

    /// <summary>The evenly spaced case the axis exists for: 1 Jan, 2 Jan and 31 Dec.</summary>
    private static readonly DateTime[] Uneven = { Day(2026), Day(2026, 1, 2), Day(2026, 12, 31) };

    private static XYPoint[] Points(params DateTime[] dates) => dates.Select((d, i) => new XYPoint(d, i + 1)).ToArray();

    private static ChartBuilder Chart() => ChartBuilder.Create().Size(700, 400).HideLegend();

    private static SvgGeometry Draw(ChartBuilder chart) => Parse(chart.AsStatic().RenderToSvg());

    /// <summary>Pixel of a date when the plot runs from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static double At(SvgGeometry g, DateTime date, DateTime from, DateTime to)
        => g.Plot.X + (date - from).TotalDays / (to - from).TotalDays * g.Plot.Width;

    // ── Positions ────────────────────────────────────────────────────────────

    [Fact]
    public void Dates_AreSpacedByTime()
    {
        var chart = Chart().Series(s => s.AddLine("s", Points(Uneven)));
        var g = Draw(chart);

        Assert.Equal(AxisType.Time, chart.GetOptions().XAxis.Type);
        SamePixel(g.Plot.X, g.Paths[0][0].X);
        SamePixel(g.Plot.X + g.Plot.Width / 364, g.Paths[0][1].X);
        SamePixel(g.Plot.Right, g.Paths[0][2].X);
    }

    [Fact]
    public void DatesOnTheAxis_WorkForPlainValues()
    {
        var points = Draw(Chart().Series(s => s.AddLine("s", Points(Uneven)))).Paths[0];
        var values = Draw(Chart().XAxisTime(Uneven).Series(s => s.AddLine("s", new double[] { 1, 2, 3 }))).Paths[0];
        Assert.Equal(points, values);
    }

    [Fact]
    public void XAxisDateTime_StillSpacesEvenly()
    {
        var g = Draw(Chart().XAxisDateTime(Uneven, "d MMM").Series(s => s.AddLine("s", new double[] { 1, 2, 3 })));
        SamePixel(g.Plot.CenterX, g.Paths[0][1].X);
        Assert.Equal(new[] { "1 Jan", "2 Jan", "31 Dec" }, g.BottomLabels.Select(l => l.Text));
    }

    public static IEnumerable<object[]> EveryType()
    {
        var values = new double[] { 3, 5, 4 };
        var ranges = new RangePoint[] { new(1, 3), new(2, 5), new(1, 4) };
        var boxes = new BoxPlotPoint[] { new(1, 2, 3, 4, 5), new(1, 2, 3, 4, 5), new(1, 2, 3, 4, 5) };
        var candles = new OhlcPoint[] { new(2, 5, 1, 4), new(2, 5, 1, 4), new(2, 5, 1, 4) };
        foreach (var (type, add) in new (string, Action<ChartSeriesBuilder>)[]
        {
            ("line", s => s.AddLine("s", values)), ("spline", s => s.AddSpline("s", values)), ("area", s => s.AddArea("s", values)),
            ("scatter", s => s.AddScatter("s", values)), ("column", s => s.AddColumn("s", values)), ("waterfall", s => s.AddWaterfall("s", values)),
            ("column range", s => s.AddColumnRange("s", ranges)), ("area range", s => s.AddAreaRange("s", ranges)),
            ("error bar", s => s.AddErrorBar("s", ranges)), ("dumbbell", s => s.AddDumbbell("s", ranges)),
            ("box plot", s => s.AddBoxPlot("s", boxes)), ("candlestick", s => s.AddCandlestick("s", candles)), ("ohlc", s => s.AddOhlc("s", candles)),
        })
            yield return new object[] { type, add };
    }

    /// <summary>The tooltip anchor is at the centre of each mark, so it tells where a point was drawn.</summary>
    [Theory]
    [MemberData(nameof(EveryType))]
    public void EveryVerticalType_IsPlacedByTime(string type, Action<ChartSeriesBuilder> add)
    {
        foreach (var stacking in new[] { Stacking.None, Stacking.Normal })
        {
            var dates = new[] { Day(2026, 3, 2), Day(2026, 3, 3), Day(2026, 3, 11) };
            var chart = Chart().XAxisTime(dates).Series(add);
            chart.GetOptions().Stacking = stacking;
            string svg = chart.AsInteractive().RenderToSvg();

            var x = Regex.Matches(svg, " data-ax=\"([^\"]+)\"").Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.Equal(3, x.Count);
            double day = (x[2] - x[0]) / 9;
            SamePixel(x[0] + day, x[1], type);

            var g = Draw(chart);
            Assert.True(x[0] >= g.Plot.X && x[2] <= g.Plot.Right, "inside the plot");
            var label = g.BottomLabels.Single(l => l.Text == "3 Mar");
            SamePixel(label.X, x[1], "stands above its label");
        }
    }

    [Fact]
    public void Columns_AreNotCutOff_AndLeaveGapsForMissingDays()
    {
        // Friday, Monday, Tuesday
        var g = Draw(Chart().Series(s => s.AddColumn("s", Points(Day(2026, 3, 6), Day(2026, 3, 9), Day(2026, 3, 10)))));

        double day = g.Rects[2].CenterX - g.Rects[1].CenterX;
        SamePixel(3 * day, g.Rects[1].CenterX - g.Rects[0].CenterX, "weekend");
        Assert.True(g.Rects[0].X > g.Plot.X && g.Rects[2].Right < g.Plot.Right);
        SamePixel(g.Plot.X + day / 2, g.Rects[0].CenterX, "half a day of room before the first column");
    }

    [Fact]
    public void MinAndMax_AreDates()
    {
        var g = Draw(Chart()
            .XAxis(x => { x.Min = Day(2026).ToOADate(); x.Max = Day(2027).ToOADate(); })
            .Series(s => s.AddLine("s", Points(Day(2026, 3, 1), Day(2026, 9, 1)))));

        SamePixel(At(g, Day(2026, 3, 1), Day(2026), Day(2027)), g.Paths[0][0].X);
        SamePixel(At(g, Day(2026, 9, 1), Day(2026), Day(2027)), g.Paths[0][1].X);
    }

    [Fact]
    public void AnnotationsAndPlotLines_TakeDates()
    {
        double x = Day(2026, 7, 1).ToOADate();
        var g = Draw(Chart().Annotations(a => a.Circle(x, 2, 5))
            .XAxis(a => a.PlotLines.Add(new PlotLine { Value = x, Color = "#111111" }))
            .Series(s => s.AddLine("s", Points(Uneven))));

        double expected = At(g, Day(2026, 7, 1), Uneven[0], Uneven[2]);
        SamePixel(expected, g.Circles[^1].Cx);
        SamePixel(expected, Num(g.Elements("line").Single(l => (string?)l.Attribute("stroke") == "#111111"), "x1"));
    }

    [Fact]
    public void ValuesWithoutADate_AreLeftOut()
    {
        string svg = Chart().AsInteractive().XAxisTime(Uneven.Take(2)).Series(s => s.AddLine("s", new double[] { 1, 2, 3 })).RenderToSvg();
        Assert.Equal(2, Regex.Matches(svg, "class=\"data-point\"").Count);
        Assert.DoesNotContain("NaN", svg);
    }

    [Fact]
    public void WithoutAnyDate_NothingIsLabelled()
    {
        var g = Draw(Chart().XAxisTime().Series(s => s.AddLine("s", new double[] { 1, 2, 3 })));
        Assert.Empty(g.BottomLabels);
        Assert.Empty(g.Paths);
    }

    [Fact]
    public void Categories_AreIgnored()
    {
        var chart = Chart().XAxis("Date", "a", "b", "c").Series(s => s.AddLine("s", Points(Uneven)));
        var g = Draw(chart);
        SamePixel(g.Plot.X + g.Plot.Width / 364, g.Paths[0][1].X);
        Assert.DoesNotContain(g.BottomLabels, l => l.Text == "a");
        Assert.Equal(3, chart.GetOptions().XAxis.Categories.Count);   // rendering leaves the options alone
    }

    // ── Labels ───────────────────────────────────────────────────────────────

    public static IEnumerable<object[]> Spans => new (DateTime From, DateTime To, string[] Labels)[]
    {
        (Day(2026, 5, 4, 10, 0, 0), Day(2026, 5, 4, 10, 1, 0), new[] { "10:00:00", "10:00:15", "10:00:30", "10:00:45", "10:01:00" }),
        (Day(2026, 5, 4, 9, 50), Day(2026, 5, 4, 12, 10), new[] { "10:00", "10:15", "10:30", "10:45", "11:00", "11:15", "11:30", "11:45", "12:00" }),
        (Day(2026, 5, 4, 7), Day(2026, 5, 6, 5), new[] { "12:00", "18:00", "5 May", "06:00", "12:00", "18:00", "6 May" }),
        (Day(2026, 5, 4), Day(2026, 5, 9), new[] { "4 May", "5 May", "6 May", "7 May", "8 May", "9 May" }),
        (Day(2026, 1, 29), Day(2026, 2, 14), new[] { "29 Jan", "31 Jan", "2 Feb", "4 Feb", "6 Feb", "8 Feb", "10 Feb", "12 Feb", "14 Feb" }),
        (Day(2026, 1, 5), Day(2026, 3, 1), new[] { "5 Jan", "12 Jan", "19 Jan", "26 Jan", "2 Feb", "9 Feb", "16 Feb", "23 Feb" }),
        (Day(2026, 1, 15), Day(2026, 7, 20), new[] { "Feb 2026", "Mar 2026", "Apr 2026", "May 2026", "Jun 2026", "Jul 2026" }),
        (Day(2025), Day(2026, 12, 1), new[] { "Jan 2025", "Apr 2025", "Jul 2025", "Oct 2025", "Jan 2026", "Apr 2026", "Jul 2026", "Oct 2026" }),
        (Day(2015, 6, 1), Day(2026, 6, 1), new[] { "2016", "2017", "2018", "2019", "2020", "2021", "2022", "2023", "2024", "2025", "2026" }),
        (Day(1900), Day(2026), new[] { "1900", "1910", "1920", "1930", "1940", "1950", "1960", "1970", "1980", "1990", "2000", "2010", "2020" }),
    }.Select(s => new object[] { s.From, s.To, s.Labels });

    [Theory]
    [MemberData(nameof(Spans))]
    public void Labels_StandAtRoundTimes(DateTime from, DateTime to, string[] labels)
    {
        // Dates off the first of the month keep the data itself from deciding the unit.
        var g = Draw(Chart().Series(s => s.AddLine("s", Points(from, from + TimeSpan.FromTicks((to - from).Ticks / 3), to))));
        Assert.Equal(labels, g.BottomLabels.Select(l => l.Text));
        NumericXTests.AssertNoOverlap(g);
    }

    [Fact]
    public void Labels_StandWhereTheirDateIs()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", Points(Day(2026, 1, 15), Day(2026, 3, 9), Day(2026, 7, 20)))));
        foreach (var (text, x) in g.BottomLabels)
            SamePixel(At(g, DateTime.ParseExact(text, "MMM yyyy", null), Day(2026, 1, 15), Day(2026, 7, 20)), x, text);
    }

    /// <summary>Daily values get no labels at 06:00, and monthly ones none at the 8th.</summary>
    [Fact]
    public void Labels_AreNotFinerThanTheData()
    {
        string[] Labels(params DateTime[] d) => Draw(Chart().Series(s => s.AddLine("s", Points(d)))).BottomLabels.Select(l => l.Text).ToArray();

        Assert.Equal(new[] { "4 May", "5 May" }, Labels(Day(2026, 5, 4), Day(2026, 5, 5)));
        Assert.Equal(new[] { "Mar 2026", "Apr 2026", "May 2026" }, Labels(Day(2026, 3), Day(2026, 4), Day(2026, 5)));
        Assert.Equal(new[] { "2024", "2025", "2026" }, Labels(Day(2024), Day(2025), Day(2026)));
    }

    [Fact]
    public void Format_AppliesToEveryLabel_AndIsNotCrowded()
    {
        var g = Draw(Chart().XAxisTime("dddd, d MMMM yyyy").Series(s => s.AddLine("s", Points(Day(2026, 5, 4), Day(2026, 5, 9), Day(2026, 5, 25)))));

        Assert.Equal("Monday, 4 May 2026", g.BottomLabels[0].Text);
        Assert.True(g.BottomLabels.Count >= 2);
        NumericXTests.AssertNoOverlap(g);
    }

    [Fact]
    public void Format_CanBeGivenBeforeOrAfterTheData()
    {
        var before = Draw(Chart().XAxisTime("MM/yy").Series(s => s.AddLine("s", Points(Uneven))));
        var after = Draw(Chart().Series(s => s.AddLine("s", Points(Uneven))).XAxisTime("MM/yy"));
        Assert.Equal("01/26", before.BottomLabels[0].Text);
        Assert.Equal(before.BottomLabels, after.BottomLabels);
    }

    [Fact]
    public void InvalidFormat_IsRejectedAtOnce()
        => Assert.Throws<FormatException>(() => Chart().XAxisTime("%"));

    [Fact]
    public void SameLabelTwice_IsAvoided()
    {
        var g = Draw(Chart().XAxisTime("yyyy").Series(s => s.AddLine("s", Points(Day(2023, 2, 3), Day(2024, 6, 1), Day(2026, 5, 4)))));
        Assert.Equal(new[] { "2024", "2025", "2026" }, g.BottomLabels.Select(l => l.Text));
    }

    [Fact]
    public void Labels_FollowTheCulture()
    {
        var g = Draw(Chart().Culture("de-DE").Series(s => s.AddLine("s", Points(Day(2026, 2, 15), Day(2026, 4, 1), Day(2026, 6, 20)))));
        Assert.Contains(g.BottomLabels, l => l.Text.StartsWith("Mai"));
    }

    /// <summary>The Um al-Qura calendar ends in 2077 and .NET throws beyond that.</summary>
    [Fact]
    public void DatesOutsideTheCalendarOfTheCulture_AreStillDrawn()
    {
        var g = Draw(Chart().Culture("ar-SA").Series(s => s.AddLine("s", Points(Day(2060), Day(2090), Day(2120)))));
        Assert.NotEmpty(g.BottomLabels);
    }

    [Fact]
    public void TickInterval_IsInDays()
    {
        var g = Draw(Chart().XAxisTickInterval(7).Series(s => s.AddLine("s", Points(Day(2026, 5, 4), Day(2026, 5, 9), Day(2026, 5, 26)))));
        Assert.Equal(new[] { "4 May", "11 May", "18 May", "25 May" }, g.BottomLabels.Select(l => l.Text));
    }

    [Theory]
    [InlineData(1, 9999)]
    [InlineData(1, 2)]
    [InlineData(9998, 9999)]
    public void ExtremeYears_Work(int from, int to)
    {
        var g = Draw(Chart().Series(s => s.AddColumn("s", Points(Day(from), Day(to, 12, 31)))));
        Assert.NotEmpty(g.BottomLabels);
        NumericXTests.AssertNoOverlap(g);
    }

    [Fact]
    public void TimesBefore1900_AreInOrder()
    {
        var g = Draw(Chart().Series(s => s.AddLine("s", Points(Day(1850, 1, 1, 6), Day(1850, 1, 1, 12), Day(1850, 1, 1, 18)))));
        SamePixel(g.Plot.CenterX, g.Paths[0][1].X);
        SamePixel(g.Plot.Right, g.Paths[0][2].X);
        Assert.Contains(g.BottomLabels, l => l.Text == "12:00");
    }

    [Fact]
    public void OneDate_IsInTheMiddle_WithItsLabel()
    {
        foreach (var add in new Action<ChartSeriesBuilder>[] { s => s.AddScatter("s", Points(Day(2026, 5, 4))), s => s.AddColumn("s", Points(Day(2026, 5, 4))) })
        {
            var g = Draw(Chart().Series(add));
            var label = g.BottomLabels.Single(l => l.Text == "4 May");
            SamePixel(g.Plot.CenterX, label.X);
        }
    }

    [Fact]
    public void LastLabel_StaysInsideThePicture()
    {
        var g = Draw(Chart().XAxisTime("dd MMMM yyyy").Series(s => s.AddLine("s", Points(Day(2026, 5, 4), Day(2026, 5, 5), Day(2026, 5, 6)))));
        var (text, x) = g.BottomLabels[^1];
        Assert.Equal("06 May 2026", text);
        Assert.True(x + text.Length * 12 * 0.6 / 2 <= 700, "the last label is cut off");
    }

    /// <summary>Zooming with the range selector moves points by their date, not by their index.</summary>
    [Fact]
    public void RangeSelector_KnowsThePositionOfEveryPoint()
    {
        string svg = Chart().AsInteractive().RangeSelector(r => r.Enabled = true).Series(s => s.AddLine("s", Points(Day(2026, 5, 1), Day(2026, 5, 2), Day(2026, 5, 11)))).RenderToSvg();
        Assert.Contains("\"x\":[0,0.1,1]", svg);
        Assert.Contains("var cats = [];", svg);
        Assert.Matches("var ticks = \\[\\[\\[0,\"1 May\"\\]", svg);
        Assert.Contains("-rs-xg\"", svg);
    }

    /// <summary>The connector joins the bars even when days are missing between them.</summary>
    [Fact]
    public void WaterfallConnectors_SpanMissingDays()
    {
        var g = Draw(Chart().XAxisTime(new[] { Day(2026, 5, 1), Day(2026, 5, 2), Day(2026, 5, 6) }).Series(s => s.AddWaterfall("s", new double[] { 3, 5, 4 })));
        var last = g.Elements("line").Last(l => (string?)l.Attribute("stroke-dasharray") == "2,2");
        Assert.True(Num(last, "x1") - g.Rects[1].Right < g.Rects[1].Width / 2, "starts at the bar before");
    }

    // ── Text ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Tooltips_StateTheDate_WithTheTimeWhenThereIsOne()
    {
        string daily = Chart().AsInteractive().Series(s => s.AddLine("s", Points(Uneven))).RenderToSvg();
        Assert.Contains("data-xlabel=\"31 Dec 2026\"", daily);
        Assert.Contains(">31 Dec 2026</text>", daily);

        string hourly = Chart().AsInteractive().Series(s => s.AddLine("s", Points(Day(2026, 5, 4), Day(2026, 5, 4, 13, 30)))).RenderToSvg();
        Assert.Contains("data-xlabel=\"4 May 2026 00:00\"", hourly);
        Assert.Contains("data-xlabel=\"4 May 2026 13:30\"", hourly);
    }

    [Fact]
    public void Description_StatesThePeriod()
        => Assert.Contains("X axis from 1 Jan 2026 to 31 Dec 2026.", Chart().Series(s => s.AddLine("s", Points(Uneven))).RenderToSvg());

    // ── Builder ──────────────────────────────────────────────────────────────

    [Fact]
    public void Bind_ReadsDates()
    {
        var items = new[] { (On: Uneven[0], Total: 5m), (On: Uneven[1], Total: 7m), (On: Uneven[2], Total: 6m) };
        var chart = Chart().Bind(items, b => b.X(x => x.On).AddColumn("a", x => x.Total).AddLine("b", x => x.Total));

        Assert.Equal(AxisType.Time, chart.GetOptions().XAxis.Type);
        Assert.All(chart.GetOptions().Series, s => Assert.Equal(Uneven.Select(d => d.ToOADate()), s.XValues));
    }

    [Fact]
    public void NumbersAndDates_CannotShareAnAxis()
    {
        var number = new[] { new XYPoint(1, 1) };
        var date = Points(Uneven);
        Assert.Throws<ArgumentException>(() => Chart().Series(s => s.AddLine("a", number).AddLine("b", date)));
        Assert.Throws<ArgumentException>(() => Chart().Series(s => s.AddLine("a", number.Concat(date))));
        // Numbers are fine on an axis that is known to show dates.
        Chart().XAxisTime().Series(s => s.AddLine("a", new[] { new XYPoint(Uneven[0].ToOADate(), 1) }).AddLine("b", date));
    }

    /// <summary>The check covers the whole chart, however its series are added.</summary>
    [Fact]
    public void NumbersAndDates_CannotShareAnAxis_AcrossCalls()
    {
        var number = new[] { new XYPoint(1, 1) };
        var bubble = new[] { new BubblePoint(1, 1, 1) };
        ChartBuilder Dates() => Chart().Series(s => s.AddLine("a", Points(Uneven)));

        Assert.Throws<ArgumentException>(() => Dates().Series(s => s.AddLine("b", number)));
        Assert.Throws<ArgumentException>(() => Dates().Fork().Series(s => s.AddLine("b", number)));
        Assert.Throws<ArgumentException>(() => Dates().Bind(new[] { 1, 2 }, b => b.X(i => i).AddLine("b", i => i)));
        Assert.Throws<ArgumentException>(() => Dates().Series(s => s.AddBubble("b", bubble)));
        Assert.Throws<ArgumentException>(() => Chart().Series(s => s.AddBubble("b", bubble)).Series(s => s.AddLine("a", Points(Uneven))));
        Assert.Throws<ArgumentException>(() => Chart().Series(s => s.AddLine("b", number)).Series(s => s.AddLine("a", Points(Uneven))));

        Dates().Series(s => s.AddLine("more dates", Points(Uneven)).AddLine("by position", new double[] { 1, 2, 3 }));
        Dates().XAxisTime("d MMM").Series(s => s.AddLine("days", new[] { new XYPoint(Uneven[0].ToOADate(), 1) }));
    }

    [Fact]
    public void Numbers_AreFineOnceTheDatesAreGone()
    {
        var chart = Chart().Series(s => s.AddLine("a", Points(Uneven))).ClearSeries()
            .Series(s => s.AddLine("b", new XYPoint[] { new(1, 1), new(3, 2) }));
        Assert.Equal(AxisType.Linear, chart.GetOptions().XAxis.Type);
    }

    [Fact]
    public void DataQuality_ReportsValuesWithoutADate()
    {
        var report = Chart().XAxisTime(Uneven.Take(2)).Series(s => s.AddLine("s", new double[] { 1, 2, 3 })).AnalyzeDataQuality();
        Assert.Contains(report.Warnings, w => w.Category == "MissingXValues");
    }

    [Fact]
    public void XYPoint_CountsDaysLikeOADates()
    {
        var p = new XYPoint(Day(2026, 5, 4, 18), 3);
        Assert.Equal((Day(2026, 5, 4, 18).ToOADate(), 3d, true), (p.X, p.Y, p.IsDate));
        Assert.False(new XYPoint(1, null).IsDate);
    }
}
