using System;
using System.Collections.Generic;
using System.Globalization;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;

namespace TerraFluent.Chart.Reporting.Rendering
{
    public partial class SvgRenderer
    {
        /// <summary>
        /// Where things stand along the X axis of one chart. Built once per render and asked by every
        /// renderer, the axis labels, plot bands and annotations, so that they always agree.
        /// <para>
        /// The axis works in one of three ways: on categories, each point has a slot of its own; without
        /// them, points are spread over the plot by index; and a <see cref="IsContinuous">continuous</see>
        /// axis places each point by its X value or date.
        /// </para>
        /// </summary>
        private sealed class XScale
        {
            private readonly ChartOptions _options;
            private readonly int _plotWidth;
            private readonly double _slotUnits;   // continuous: width of a column slot in axis units
            private readonly string _dateFormat = "d MMM yyyy";
            private readonly TimeUnit _finest = TimeUnit.Second;
            private readonly double _firstX;      // continuous: the lowest X value, before any padding
            private readonly bool _hasData;

            public ChartOptions Options => _options;

            /// <summary>Points are placed by an X value or a date instead of evenly.</summary>
            public bool IsContinuous { get; }

            /// <summary>X values are dates, counted in days.</summary>
            public bool IsTime { get; }

            /// <summary>Lowest value of a numeric axis: an X value, or a point index.</summary>
            public double Min { get; }

            /// <summary>Highest value of a numeric axis.</summary>
            public double Max { get; }

            private int CategoryCount { get; }

            public XScale(ChartOptions options, int plotWidth)
            {
                _options      = options;
                _plotWidth    = plotWidth;
                IsTime        = options.XAxis.Type == AxisType.Time;
                CategoryCount = IsTime ? 0 : options.XAxis.Categories?.Count ?? 0;
                bool bubbles  = options.Series.Exists(s => s.Visible && s.Type == ChartType.Bubble && s.BubbleData.Count > 0);
                bool ownX     = options.Series.Exists(s => s.Visible && s.XValues.Count > 0);
                IsContinuous  = IsTime || (CategoryCount == 0 && (ownX || bubbles));

                if (!IsContinuous)
                {
                    (Min, Max) = bubbles ? BubbleBounds() : IndexBounds();
                    return;
                }

                // X values of all points, and of those drawn as columns, boxes or candles, which need room.
                var all   = new List<double>();
                var slots = new List<double>();
                foreach (var s in options.Series)
                {
                    if (!s.Visible) continue;
                    if (s.Type == ChartType.Bubble)
                    {
                        foreach (var p in s.BubbleData) all.Add(p.X);
                        continue;
                    }
                    int count = PointCount(s);
                    for (int i = 0; i < count; i++)
                    {
                        double x = XValueOf(options, s, i);
                        if (!IsFinite(x)) continue;
                        all.Add(x);
                        if (!IsEdgeToEdge(s.Type)) slots.Add(x);
                    }
                }

                var axis = options.XAxis;
                _hasData = all.Count > 0;
                if (!_hasData)
                {
                    Min = axis.Min ?? (axis.Max - 1) ?? 0;
                    Max = axis.Max > Min ? axis.Max.Value : Min + 1;
                    _firstX = Min;
                    return;
                }

                all.Sort();
                slots.Sort();
                double min = all[0], max = all[all.Count - 1];
                _firstX = min;
                if (IsTime) (_finest, _dateFormat) = Granularity(all);

                double alone = !IsTime ? NiceStep(Math.Abs(min) / 5) : _finest < TimeUnit.Day ? 1.0 / 24 : 1;
                if (slots.Count > 0)
                {
                    _slotUnits = SmallestGap(slots) ?? (max > min ? max - min : alone);
                    min = Math.Min(min, slots[0] - _slotUnits / 2);
                    max = Math.Max(max, slots[slots.Count - 1] + _slotUnits / 2);
                }
                else
                {
                    _slotUnits = SmallestGap(all) ?? alone;
                }

                if (IsTime)
                {
                    if (!(max > min)) (min, max) = (min - alone, max + alone);
                }
                else
                {
                    (min, max) = RoundOutward(axis.Min ?? min, axis.Max ?? max, axis.TickInterval);
                }
                Min = axis.Min ?? min;
                Max = axis.Max ?? max;
                if (!(Max > Min)) Max = Min + 1;
            }

            // -------------------------------------------------------------- positions

            /// <summary>Pixel of a value on a numeric axis (an X value, a date in days, or a point index).</summary>
            public double Pixel(double x) => PaddingLeft + (x - Min) / (Max - Min) * _plotWidth;

            /// <summary>Pixel an annotation at <paramref name="x"/> points to: a value, or a category counted from 0.</summary>
            public double Anchor(double x) => CategoryCount > 0
                ? PaddingLeft + (x + 0.5) * ((double)_plotWidth / CategoryCount)
                : Pixel(x);

            /// <summary>Pixel of the end of a plot band or of a plot line; on categories, 1 is the edge between the first two.</summary>
            public double Boundary(double x) => CategoryCount > 0
                ? PaddingLeft + x * ((double)_plotWidth / CategoryCount)
                : Pixel(x);

            /// <summary>
            /// Positions for a series whose points are joined or stand alone (line, area, scatter): without
            /// categories, the first and last of <paramref name="count"/> points are on the plot edges.
            /// </summary>
            public XPositions Points(Series series, int count)
            {
                if (IsContinuous || CategoryCount > 0) return Slots(series, count);
                double step = count > 1 ? (double)_plotWidth / (count - 1) : _plotWidth / 2.0;
                return new XPositions(this, series, PaddingLeft + (count == 1 ? _plotWidth / 2.0 : 0), step, 0);
            }

            /// <summary>Positions for a series that needs a slot per point (columns, boxes, candles).</summary>
            public XPositions Slots(Series series, int count)
            {
                if (IsContinuous)
                    return new XPositions(this, series, 0, Math.Max(1, _slotUnits / (Max - Min) * _plotWidth), 0);
                double width = (double)_plotWidth / (CategoryCount > 0 ? CategoryCount : Math.Max(count, 1));
                return new XPositions(this, series, PaddingLeft, width, width / 2.0);
            }

            // -------------------------------------------------------------- text

            /// <summary>What a point stands for: its category, X value or date, or its index without any of them.</summary>
            public string Label(Series series, int i)
            {
                if (!IsContinuous && series.XValues.Count <= i && i >= CategoryCount)
                    return i.ToString(CultureInfo.InvariantCulture);
                return LabelAt(XValueOf(_options, series, i));
            }

            /// <summary>What a place on the axis stands for: a category, or the X value in full.</summary>
            public string LabelAt(double x) => x >= 0 && x < CategoryCount && x == Math.Floor(x)
                ? _options.XAxis.Categories[(int)x]
                : ValueLabel(x);

            /// <summary>An X value in full: a date, or a number in the axis' label format.</summary>
            public string ValueLabel(double x)
            {
                if (IsTime) return FormatDate(XYPoint.ToDate(x), _dateFormat, _options.DisplayCulture);
                if (!string.IsNullOrEmpty(_options.XAxis.LabelFormat))
                    return FormatAxisTick(x, _options.XAxis.LabelFormat, _options.DisplayCulture);
                string compact = FormatExactTick(x, _options.DisplayCulture), plain = PlainNumber(x);
                return plain.Length <= compact.Length ? plain : compact;
            }

            /// <summary>Attribute that tells the script the X value of a point.</summary>
            public string ValueAttribute(double x) => IsContinuous
                ? " data-x=\"" + x.ToString("R", CultureInfo.InvariantCulture) + "\""
                : string.Empty;

            /// <summary>The covered range in words for the description, or null when points have no X values.</summary>
            public string? RangeText()
            {
                if (!IsContinuous || !_hasData) return null;
                double first = double.MaxValue, last = double.MinValue;
                foreach (var s in _options.Series)
                {
                    if (!s.Visible) continue;
                    int count = s.Type == ChartType.Bubble ? s.BubbleData.Count : PointCount(s);
                    for (int i = 0; i < count; i++)
                    {
                        double x = s.Type == ChartType.Bubble ? s.BubbleData[i].X : XValueOf(_options, s, i);
                        if (!IsFinite(x)) continue;
                        first = Math.Min(first, x);
                        last  = Math.Max(last, x);
                    }
                }
                return ValueLabel(first) + " to " + ValueLabel(last);
            }

            private string PlainNumber(double x) => x.ToString("0.######", _options.DisplayCulture ?? CultureInfo.InvariantCulture);

            // -------------------------------------------------------------- ticks

            /// <summary>
            /// Labels of a continuous axis with the pixel each one marks. Automatic ones are thinned until
            /// they fit next to each other; those of an explicit tick interval are all drawn.
            /// </summary>
            /// <param name="zoom">How many times the plot is enlarged, which leaves room for finer steps.</param>
            public List<(double X, string Text)> Ticks(int zoom = 1)
            {
                if (IsTime) return _hasData || (_options.XAxis.Min.HasValue && _options.XAxis.Max.HasValue)
                    ? TimeTicks() : new List<(double, string)>();

                var values = LinearTicks(Min, Max, _options.XAxis.TickInterval ?? NiceStep((Max - Min) / 5 / zoom));
                values.RemoveAll(v => Pixel(v) < PaddingLeft - 1 || Pixel(v) > PaddingLeft + _plotWidth + 1);

                string? format = _options.XAxis.LabelFormat;
                var texts = values.ConvertAll(v => FormatAxisTick(v, format, _options.DisplayCulture));
                if (string.IsNullOrEmpty(format))
                {
                    // Thousands are abbreviated where that shortens the labels: 1k, 2k, but 2025, 2026.
                    var plain = values.ConvertAll(PlainNumber);
                    if (TotalLength(plain) < TotalLength(texts)) texts = plain;
                }

                var ticks = new List<(double X, string Text)>();
                for (int i = 0; i < values.Count; i++) ticks.Add((Pixel(values[i]), texts[i]));
                return _options.XAxis.TickInterval > 0 ? ticks : Thinned(ticks);
            }

            private static int TotalLength(List<string> texts)
            {
                int length = 0;
                foreach (var t in texts) length += t.Length;
                return length;
            }

            private List<(double X, string Text)> TimeTicks()
            {
                DateTime from = XYPoint.ToDate(Min), to = XYPoint.ToDate(Max);
                bool severalDays = from.Date != to.Date;

                if (_options.XAxis.TickInterval is double days && days > 0 && (Max - Min) / days <= MaxLinearTicks)
                {
                    var unit = days < 1.0 / 1440 ? TimeUnit.Second : days < 1 ? TimeUnit.Hour : days < 365 ? TimeUnit.Day : TimeUnit.Month;
                    var fixedTicks = new List<(double X, string Text)>();
                    double origin = _options.XAxis.Min ?? _firstX;
                    for (double k = Math.Ceiling((Min - origin) / days - 1e-9); origin + k * days <= Max + days * 1e-9; k++)
                        fixedTicks.Add(TimeTick(XYPoint.ToDate(origin + k * days), unit, severalDays));
                    return fixedTicks;
                }

                List<(double X, string Text)>? finer = null;
                foreach (var (unit, count) in TimeSteps)
                {
                    if (unit < _finest) continue;
                    if ((Max - Min) / DaysIn(unit) / count > _plotWidth / 20.0) continue;   // could never fit
                    var ticks = CalendarTimes(unit, count, from, to).ConvertAll(t => TimeTick(t, unit, severalDays));
                    if (ticks.Count < 2 && finer != null) break;
                    if (Fits(ticks)) return ticks;
                    finer = ticks;
                }
                return Thinned(finer ?? new List<(double, string)>());
            }

            private (double X, string Text) TimeTick(DateTime time, TimeUnit unit, bool severalDays)
            {
                string format =
                    unit >= TimeUnit.Year  ? "yyyy" :
                    unit >= TimeUnit.Month ? "MMM yyyy" :
                    unit >= TimeUnit.Day || (severalDays && time.TimeOfDay == TimeSpan.Zero) ? "d MMM" :
                    unit == TimeUnit.Second ? "HH:mm:ss" : "HH:mm";
                return (Pixel(XYPoint.ToX(time)), FormatDate(time, _options.XAxis.DateTimeLabelFormat ?? format, _options.DisplayCulture));
            }

            /// <summary>The round times of a calendar step from <paramref name="from"/> to <paramref name="to"/>.</summary>
            private List<DateTime> CalendarTimes(TimeUnit unit, int count, DateTime from, DateTime to)
            {
                var times = new List<DateTime>();
                if (unit >= TimeUnit.Month)
                {
                    int months = unit == TimeUnit.Year ? 12 * count : count;
                    // Counted from year 0, so that quarters start in January and decades at 2020.
                    int first = (from.Year * 12 + from.Month - 1 + months - 1) / months * months;
                    for (int m = first; m < 10000 * 12; m += months)
                    {
                        if (m < 12) continue;   // there is no year 0
                        var time = new DateTime(m / 12, m % 12 + 1, 1);
                        if (time < from) continue;
                        if (time > to) break;
                        times.Add(time);
                    }
                    return times;
                }

                // Days and weeks are counted from the first point, so that weekly data gets its own dates.
                long step   = (long)(DaysIn(unit) * TimeSpan.TicksPerDay) * count;
                long origin = unit >= TimeUnit.Day ? XYPoint.ToDate(_firstX).Date.Ticks : 0;
                long start  = from.Ticks - Mod(from.Ticks - origin, step);
                for (long t = start; t <= to.Ticks; t += step)
                    if (t >= from.Ticks) times.Add(new DateTime(t));
                return times;
            }

            private static long Mod(long value, long divisor) => ((value % divisor) + divisor) % divisor;

            private bool Fits(List<(double X, string Text)> ticks)
            {
                for (int i = 1; i < ticks.Count; i++)
                    if (ticks[i].Text == ticks[i - 1].Text
                        || ticks[i].X - ticks[i - 1].X < (LabelWidth(ticks[i].Text) + LabelWidth(ticks[i - 1].Text)) / 2 + 10)
                        return false;
                return true;
            }

            /// <summary>Every second label, or every third and so on: as many as fit.</summary>
            private List<(double X, string Text)> Thinned(List<(double X, string Text)> ticks)
            {
                for (int stride = 1; stride < ticks.Count; stride++)
                {
                    var some = new List<(double X, string Text)>();
                    for (int i = 0; i < ticks.Count; i += stride) some.Add(ticks[i]);
                    if (Fits(some)) return some;
                }
                return ticks.Count > 1 ? ticks.GetRange(0, 1) : ticks;
            }

            /// <summary>Estimated width of an axis label in pixels.</summary>
            public double LabelWidth(string text) => TextLength(text) * AxisLabelPx(_options) * 0.6;

            // -------------------------------------------------------------- range

            /// <summary>
            /// The coarsest unit all dates agree on, and the format that states them in full. Daily values
            /// need no labels at 06:00, and monthly ones none in the middle of a month.
            /// </summary>
            private static (TimeUnit Finest, string Format) Granularity(List<double> dates)
            {
                bool seconds = false, times = false, days = false, months = false;
                foreach (double x in dates)
                {
                    var d = XYPoint.ToDate(x);
                    seconds |= d.Ticks % TimeSpan.TicksPerMinute != 0;
                    times   |= d.TimeOfDay != TimeSpan.Zero;
                    days    |= d.Day != 1;
                    months  |= d.Month != 1;
                }
                if (times) return (TimeUnit.Second, seconds ? "d MMM yyyy HH:mm:ss" : "d MMM yyyy HH:mm");
                return (days ? TimeUnit.Day : months ? TimeUnit.Month : TimeUnit.Year, "d MMM yyyy");
            }

            /// <summary>Smallest distance between two different values of a sorted list, or null without any.</summary>
            private static double? SmallestGap(List<double> sorted)
            {
                double? gap = null;
                for (int i = 1; i < sorted.Count; i++)
                {
                    double d = sorted[i] - sorted[i - 1];
                    if (d > 0 && !(d >= gap)) gap = d;
                }
                return gap;
            }

            /// <summary>Bubbles over categories: X counts the categories, unless it leaves their range.</summary>
            private (double Min, double Max) BubbleBounds()
            {
                var axis = _options.XAxis;
                double min = double.MaxValue, max = double.MinValue;
                foreach (var s in _options.Series)
                    if (s.Visible && s.Type == ChartType.Bubble)
                        foreach (var p in s.BubbleData)
                        {
                            min = Math.Min(min, p.X);
                            max = Math.Max(max, p.X);
                        }
                if (!axis.Min.HasValue && !axis.Max.HasValue && min >= 0 && max <= CategoryCount - 1)
                    return (-0.5, CategoryCount - 0.5);

                var (from, to) = RoundOutward(axis.Min ?? min, axis.Max ?? max, axis.TickInterval);
                from = axis.Min ?? from;
                to   = axis.Max ?? to;
                return to > from ? (from, to) : (from, from + 1);
            }

            /// <summary>
            /// Range of point indices. Lines and areas put the first and last point on the plot edges;
            /// columns and other slot-based types centre each point in its slot.
            /// </summary>
            private (double Min, double Max) IndexBounds()
            {
                var axis = _options.XAxis;
                int points = 0;
                bool edgeToEdge = true;
                foreach (var s in _options.Series)
                {
                    if (!s.Visible) continue;
                    if (points == 0) edgeToEdge = IsEdgeToEdge(s.Type);
                    points = Math.Max(points, PointCount(s));
                }
                double lead = edgeToEdge && points > 1 ? 0 : 0.5;
                double min  = axis.Min ?? -lead;
                double max  = axis.Max ?? min + Math.Max(points - 1, 0) + 2 * lead;
                return max - min > double.Epsilon ? (min, max) : (min, min + 1);
            }
        }

        /// <summary>Positions of the points of one series along the X axis. See <see cref="XScale"/>.</summary>
        private readonly struct XPositions
        {
            private readonly XScale _scale;
            private readonly Series _series;
            private readonly double _start;
            private readonly double _offset;

            /// <summary>Pixels available to each point: a slot, or the distance to the next point.</summary>
            public double Width { get; }

            public XPositions(XScale scale, Series series, double start, double width, double offset)
            {
                _scale  = scale;
                _series = series;
                _start  = start;
                _offset = offset;
                Width   = width;
            }

            /// <summary>True on a numeric or time axis.</summary>
            public bool IsContinuous => _scale.IsContinuous;

            /// <summary>True when the points are placed by X value rather than evenly.</summary>
            public bool IsByX => _scale.IsContinuous || _series.XValues.Count > 0;

            /// <summary>Pixel at the centre of point <paramref name="i"/>; NaN when it has no usable X value.</summary>
            public double Center(int i) => _scale.IsContinuous
                ? _scale.Pixel(X(i))
                : _start + _offset + (_series.XValues.Count > 0 ? X(i) : i) * Width;

            /// <summary>Left edge of the slot of point <paramref name="i"/>.</summary>
            public double Left(int i) => IsByX
                ? Center(i) - Width / 2.0
                : _start + Width * i;

            /// <summary>False when point <paramref name="i"/> has no usable X value and cannot be drawn.</summary>
            public bool Has(int i) => !IsByX || IsFinite(X(i));

            /// <summary>What point <paramref name="i"/> stands for on the X axis.</summary>
            public string Label(int i) => _scale.Label(_series, i);

            /// <summary>Tells the script the X value of a point, so that shared tooltips pair points by it.</summary>
            public string Attribute(int i) => _scale.IsContinuous ? _scale.ValueAttribute(X(i)) : string.Empty;

            private double X(int i) => _scale.IsContinuous
                ? XValueOf(_scale.Options, _series, i)
                : i < _series.XValues.Count ? _series.XValues[i] : double.NaN;
        }

        // ------------------------------------------------------------------ X values of points

        /// <summary>
        /// X value of a point on a continuous axis: its own, else the date the axis gives it, else its
        /// index. NaN when it has none.
        /// </summary>
        private static double XValueOf(ChartOptions options, Series series, int i)
        {
            if (series.XValues.Count > 0) return i < series.XValues.Count ? series.XValues[i] : double.NaN;
            if (options.XAxis.Type != AxisType.Time) return i;
            var dates = options.XAxis.DateTimeValues;
            return i < dates.Count ? XYPoint.ToX(dates[i]) : double.NaN;
        }

        /// <summary>
        /// Finds the point of <paramref name="other"/> that has the same place on the X axis as a point of
        /// <paramref name="series"/>, by index; −1 when there is none.
        /// </summary>
        private static Func<int, int> PeerLookup(ChartOptions options, Series series, Series other)
        {
            if (series.XValues.Count == 0 && other.XValues.Count == 0) return i => i < other.Data.Count ? i : -1;

            var byX = new Dictionary<double, int>();
            for (int j = 0; j < other.Data.Count; j++)
            {
                double x = XValueOf(options, other, j);
                if (IsFinite(x) && !byX.ContainsKey(x)) byX.Add(x, j);
            }
            return i =>
            {
                double x = XValueOf(options, series, i);
                return IsFinite(x) && byX.TryGetValue(x, out int j) ? j : -1;
            };
        }

        /// <summary>Number of points of a series that is drawn along the X axis.</summary>
        private static int PointCount(Series s) => Math.Max(s.Data.Count, Math.Max(s.RangeData.Count,
            Math.Max(s.BoxPlotData.Count, s.OhlcData.Count)));

        /// <summary>True for types whose first and last point may touch the edges of the plot.</summary>
        private static bool IsEdgeToEdge(ChartType type)
            => type == ChartType.Line || type == ChartType.Spline || type == ChartType.Area
            || type == ChartType.Scatter || type == ChartType.AreaRange || type == ChartType.Stream;

        // ------------------------------------------------------------------ calendar

        private enum TimeUnit { Second, Minute, Hour, Day, Week, Month, Year }

        /// <summary>
        /// Steps between the labels of a time axis, finest first. Half days and fortnights are left out:
        /// where only those would fit, whole days and months read better.
        /// </summary>
        private static readonly (TimeUnit Unit, int Count)[] TimeSteps =
        {
            (TimeUnit.Second, 1), (TimeUnit.Second, 5), (TimeUnit.Second, 15), (TimeUnit.Second, 30),
            (TimeUnit.Minute, 1), (TimeUnit.Minute, 5), (TimeUnit.Minute, 15), (TimeUnit.Minute, 30),
            (TimeUnit.Hour, 1), (TimeUnit.Hour, 3), (TimeUnit.Hour, 6),
            (TimeUnit.Day, 1), (TimeUnit.Day, 2), (TimeUnit.Week, 1),
            (TimeUnit.Month, 1), (TimeUnit.Month, 2), (TimeUnit.Month, 3), (TimeUnit.Month, 6),
            (TimeUnit.Year, 1), (TimeUnit.Year, 2), (TimeUnit.Year, 5), (TimeUnit.Year, 10), (TimeUnit.Year, 20),
            (TimeUnit.Year, 50), (TimeUnit.Year, 100), (TimeUnit.Year, 200), (TimeUnit.Year, 500), (TimeUnit.Year, 1000),
        };

        private static double DaysIn(TimeUnit unit) => unit switch
        {
            TimeUnit.Second => 1.0 / 86400,
            TimeUnit.Minute => 1.0 / 1440,
            TimeUnit.Hour   => 1.0 / 24,
            TimeUnit.Day    => 1,
            TimeUnit.Week   => 7,
            TimeUnit.Month  => 30.4,
            _               => 365.2,
        };

        /// <summary>Formats a date, falling back where the culture's calendar or the format cannot.</summary>
        private static string FormatDate(DateTime date, string format, CultureInfo? culture)
        {
            try { return date.ToString(format, culture ?? CultureInfo.InvariantCulture); }
            catch (ArgumentOutOfRangeException) { return date.ToString(format, CultureInfo.InvariantCulture); }
            catch (FormatException) { return date.ToString("d MMM yyyy", CultureInfo.InvariantCulture); }
        }
    }
}
