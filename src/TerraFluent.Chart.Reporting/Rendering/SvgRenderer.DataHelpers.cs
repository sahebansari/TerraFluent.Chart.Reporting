using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TerraFluent.Chart.Reporting.Analysis;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;

namespace TerraFluent.Chart.Reporting.Rendering
{
    public partial class SvgRenderer
    {
        /// <summary>Most data rows a table lists; a longer one ends with a line saying what is left out.</summary>
        private const int MaxDataTableRows = 30;

        /// <summary>Visible series with one plain value per category: the columns of the data table.</summary>
        private static List<Series> DataTableColumns(ChartOptions options)
            => options.Series.FindAll(s => s.Visible && s.Data.Count > 0 && (
                s.Type == ChartType.Line || s.Type == ChartType.Spline || s.Type == ChartType.Area ||
                s.Type == ChartType.Column || s.Type == ChartType.Bar || s.Type == ChartType.Scatter));

        /// <summary>Rows needed to list every category and every value, before any cut-off.</summary>
        private static int DataTableRowCount(ChartOptions options)
        {
            var cols = DataTableColumns(options);
            if (cols.Count == 0) return 0;
            int rows = options.XAxis?.Categories?.Count ?? 0;
            foreach (var s in cols) rows = Math.Max(rows, s.Data.Count);
            return rows;
        }

        /// <summary>Pixel height of the data table for <paramref name="totalRows"/> rows; 0 when it is empty.</summary>
        private static int DataTableHeight(ChartOptions options, int totalRows)
        {
            if (totalRows == 0) return 0;
            int lines = 1 + Math.Min(totalRows, MaxDataTableRows) + (totalRows > MaxDataTableRows ? 1 : 0);
            return lines * options.DataTable.RowHeight + 16; // 16 = padding
        }

        /// <summary>
        /// A table cell in full: the series' data-label format when it has one, otherwise the plain
        /// number. Nothing is abbreviated or rounded beyond what a <c>{value:fmt}</c> asks for.
        /// </summary>
        private static string FormatTableValue(double v, string? format, CultureInfo? culture)
            // 15 significant digits is every digit a double holds reliably, so 0.1 + 0.2 reads "0.3".
            => ApplyValueTemplate(string.IsNullOrEmpty(format) ? "{value}" : format!, v, culture,
                (n, ci) => n.ToString("G15", ci));

        private static void AppendDataTable(StringBuilder sb, ChartOptions options, int svgWidth,
            int tableY, int totalRows)
        {
            int rowCount = Math.Min(totalRows, MaxDataTableRows);
            var dt      = options.DataTable;
            int rh      = dt.RowHeight;
            int fs      = dt.FontSize;
            string tc   = Escape(options.Theme.TextColor);
            string bg   = Escape(options.ResolvedBackgroundColor);

            var cols = DataTableColumns(options);
            var cats = options.XAxis?.Categories;
            int nCols = cols.Count;
            // Category label column + one value column per series
            double valColW  = (double)(svgWidth - PaddingLeft - PaddingRight) / nCols;

            // Header row background
            sb.AppendLine($"  <rect x=\"0\" y=\"{tableY}\" width=\"{svgWidth}\" height=\"{rh}\" fill=\"rgba(128,128,128,0.12)\"/>");
            // Separator line above table
            sb.AppendLine($"  <line x1=\"{PaddingLeft}\" y1=\"{tableY}\" x2=\"{svgWidth - PaddingRight}\" y2=\"{tableY}\" stroke=\"rgba(128,128,128,0.30)\" stroke-width=\"1\"/>");

            // Header cells
            double hx = PaddingLeft;
            for (int c = 0; c < nCols; c++)
            {
                double cx = hx + c * valColW + valColW / 2.0;
                sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{tableY + rh - 5}\" text-anchor=\"middle\" font-size=\"{fs}\" font-weight=\"600\" fill=\"{tc}\">{Escape(cols[c].Name)}</text>");
            }

            // Data rows
            for (int row = 0; row < rowCount; row++)
            {
                int ry = tableY + (row + 1) * rh;

                // Alternating row background
                if (row % 2 == 1)
                    sb.AppendLine($"  <rect x=\"0\" y=\"{ry}\" width=\"{svgWidth}\" height=\"{rh}\" fill=\"rgba(128,128,128,0.05)\"/>");

                // Row divider
                sb.AppendLine($"  <line x1=\"{PaddingLeft}\" y1=\"{ry}\" x2=\"{svgWidth - PaddingRight}\" y2=\"{ry}\" stroke=\"rgba(128,128,128,0.12)\" stroke-width=\"1\"/>");

                // Category label
                string catLabel = (cats != null && row < cats.Count)
                    ? cats[row]
                    : row.ToString(CultureInfo.InvariantCulture);
                sb.AppendLine($"  <text x=\"{PaddingLeft - 4}\" y=\"{ry + rh - 5}\" text-anchor=\"end\" font-size=\"{fs}\" fill=\"{tc}\">{Escape(catLabel)}</text>");

                // Value cells
                for (int c = 0; c < nCols; c++)
                {
                    double cx = hx + c * valColW + valColW / 2.0;
                    string val = (row < cols[c].Data.Count && cols[c].Data[row].HasValue)
                        ? Escape(FormatTableValue(cols[c].Data[row]!.Value, cols[c].DataLabel.FormatString, options.DisplayCulture))
                        : "\u2014"; // em-dash for null
                    string color = string.IsNullOrEmpty(cols[c].Color)
                        ? tc
                        : Escape(cols[c].Color!);
                    sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{ry + rh - 5}\" text-anchor=\"middle\" font-size=\"{fs}\" fill=\"{color}\">{val}</text>");
                }
            }

            if (totalRows > rowCount)
                sb.AppendLine($"  <text x=\"{F(svgWidth / 2.0)}\" y=\"{tableY + (rowCount + 2) * rh - 5}\" text-anchor=\"middle\" font-size=\"{fs}\" font-style=\"italic\" fill=\"{tc}\">Showing {rowCount} of {totalRows} rows</text>");
        }

        // ------------------------------------------------------------------ ARIA helpers
        /// <summary>
        /// Builds a plain-text description of the chart suitable for the SVG &lt;desc&gt; element.
        /// Screen readers expose this when they cannot render or interpret the image visually.
        /// </summary>
        private static string BuildAriaDesc(ChartOptions options)
        {
            var sb = new System.Text.StringBuilder();

            if (!string.IsNullOrEmpty(options.Title?.Text))
                sb.Append(options.Title.Text).Append(" — ");
            if (!string.IsNullOrEmpty(options.Subtitle?.Text))
                sb.Append(options.Subtitle.Text).Append(" — ");

            // Visible series names
            var names = new System.Collections.Generic.List<string>();
            foreach (var s in options.Series)
                if (s.Visible && !string.IsNullOrEmpty(s.Name)) names.Add(s.Name);
            if (names.Count == 1)
                sb.Append("Series: ").Append(names[0]).Append(". ");
            else if (names.Count > 1)
                sb.Append("Series: ").Append(string.Join(", ", names)).Append(". ");

            // X-axis category range
            var cats = options.XAxis?.Categories;
            if (cats != null && cats.Count > 0)
            {
                if (cats.Count <= 4)
                    sb.Append("Categories: ").Append(string.Join(", ", cats)).Append(". ");
                else
                    sb.Append("Categories: ").Append(cats[0]).Append(" to ").Append(cats[cats.Count - 1]).Append(". ");
            }

            // Overall value range
            double vMin = double.MaxValue, vMax = double.MinValue;
            foreach (var s in options.Series)
            {
                if (!s.Visible) continue;
                foreach (var v in s.Data)
                    if (v.HasValue) { if (v.Value < vMin) vMin = v.Value; if (v.Value > vMax) vMax = v.Value; }
            }
            if (vMin != double.MaxValue)
                sb.Append("Values range from ").Append(FormatTick(vMin, options.DisplayCulture))
                  .Append(" to ").Append(FormatTick(vMax, options.DisplayCulture)).Append(".");

            string result = sb.ToString().Trim().TrimEnd('-').Trim();
            return result.Length > 0 ? result : "Chart";
        }

        // ------------------------------------------------------------------ math helpers

        /// <summary>
        /// Converts a chart title into a safe filename for the SVG export download
        /// (ASCII letters/digits/hyphens only, max 50 chars, always ends in .svg).
        /// </summary>
        private static string SanitizeFilename(string? title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "chart.svg";
            var sb = new System.Text.StringBuilder();
            foreach (char c in title)
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
                else if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            string name = sb.ToString().Trim('-');
            if (name.Length > 50) name = name.Substring(0, 50);
            return (name.Length > 0 ? name : "chart") + ".svg";
        }

        /// <summary>
        /// Every value-axis position the series' marks reach. All range computations go through this,
        /// so a data shape added here is covered by the linear and the logarithmic range alike.
        /// </summary>
        private static IEnumerable<double> AxisValues(Series s)
        {
            if (s.Type == ChartType.Waterfall)
            {
                // Waterfall bars sit on the running total, which the raw steps never show.
                double total = 0, top = 0;
                bool[] totals = WaterfallTotalFlags(s);
                for (int i = 0; i < s.Data.Count; i++)
                {
                    if (!s.Data[i].HasValue) continue;
                    if (!totals[i]) total += s.Data[i]!.Value;
                    top = Math.Max(top, total);
                    yield return total;
                }
                yield return top * 1.1;   // headroom above the tallest bar
                yield break;
            }

            foreach (var v in s.Data) if (v.HasValue) yield return v.Value;
            foreach (var bp in s.BubbleData) yield return bp.Y;
            foreach (var rp in s.RangeData) if (IsDrawable(rp)) { yield return rp.Low; yield return rp.High; }
            foreach (var box in s.BoxPlotData) if (IsDrawable(box)) { yield return box.Low; yield return box.High; }
            foreach (var o in s.OhlcData) if (IsDrawable(o)) { yield return o.Low; yield return o.High; }
        }

        private static double ComputeYMin(List<Series> seriesList)
        {
            double min = double.MaxValue;
            foreach (var s in seriesList)
                foreach (double v in AxisValues(s))
                    if (v < min) min = v;
            return min == double.MaxValue ? 0 : Math.Min(min, 0);
        }

        private static double ComputeYMax(List<Series> seriesList)
        {
            double max = double.MinValue;
            foreach (var s in seriesList)
                foreach (double v in AxisValues(s))
                    if (v > max) max = v;
            return max == double.MinValue ? 1 : Math.Max(max, 0);
        }

        // ------------------------------------------------------------------ axis scale (linear / log)

        /// <summary>Smallest positive value an axis may represent on a logarithmic scale.</summary>
        private const double LogFloor = 1e-9;

        /// <summary><c>true</c> when the axis uses a base-10 logarithmic scale.</summary>
        private static bool IsLog(Axis? axis) => axis != null && axis.Type == Enums.AxisType.Logarithmic;

        /// <summary>
        /// Maps <paramref name="value"/> to its 0..1 fraction along an axis running from
        /// <paramref name="min"/> to <paramref name="max"/>. For linear axes this is the ordinary
        /// <c>(value - min) / (max - min)</c>; for logarithmic axes it interpolates in log-10 space.
        /// </summary>
        private static double Frac(double value, double min, double max, bool log)
        {
            if (log)
            {
                double lMin = Math.Log10(min <= 0 ? LogFloor : min);
                double lMax = Math.Log10(max <= 0 ? LogFloor : max);
                double d    = lMax - lMin;
                if (Math.Abs(d) < 1e-12) return 0;
                double lV = Math.Log10(value <= 0 ? LogFloor : value);
                return (lV - lMin) / d;
            }
            double dd = max - min;
            return Math.Abs(dd) < 1e-12 ? 0 : (value - min) / dd;
        }

        /// <summary>Smallest strictly-positive Y value across the series (for log-axis auto-floor).</summary>
        private static double ComputeYMinPositive(List<Series> seriesList)
        {
            double min = double.MaxValue;
            foreach (var s in seriesList)
                foreach (double v in AxisValues(s))
                    if (v > 0 && v < min) min = v;
            return min == double.MaxValue ? 1 : min;
        }

        /// <summary>1 when the series is plotted against the secondary Y axis, otherwise 0.</summary>
        private static int AxisIndexOf(ChartOptions options, Series series)
            => options.YAxis2 != null && series.YAxisIndex == 1 ? 1 : 0;

        /// <summary>The value axis the series is plotted against.</summary>
        private static Axis AxisOf(ChartOptions options, Series series)
            => AxisIndexOf(options, series) == 1 ? options.YAxis2! : options.YAxis;

        /// <summary>
        /// Raw (ascending) value range of the primary (<paramref name="axisIndex"/> 0) or secondary (1)
        /// Y axis. Every consumer — the axis ticks, the series renderers, plot bands/lines, annotations
        /// — must use this so they share one scale. Only visible series on that axis count and, when
        /// stacking is on, the range spans the stacked totals instead of the individual values.
        /// </summary>
        private static (double Min, double Max) ResolveAxisBounds(ChartOptions options, int axisIndex = 0)
        {
            var axis = axisIndex == 1 ? options.YAxis2! : options.YAxis;
            var list = options.Series.FindAll(s => s.Visible && AxisIndexOf(options, s) == axisIndex);
            return ResolveYBounds(axis, list, options.Stacking);
        }

        /// <summary>
        /// The range of <see cref="ResolveAxisBounds"/> in drawing direction: Start is the value at the
        /// bottom of the plot (left for horizontal bars) and End the value at the opposite edge, so the
        /// two are swapped for an inverted axis. Pass the pair straight to <see cref="Frac"/>.
        /// </summary>
        private static (double Start, double End) ResolveAxisScale(ChartOptions options, int axisIndex = 0)
        {
            var (min, max) = ResolveAxisBounds(options, axisIndex);
            bool inverted  = (axisIndex == 1 ? options.YAxis2! : options.YAxis).Inverted;
            return inverted ? (max, min) : (min, max);
        }

        /// <summary>
        /// Position (0..1) of the line single columns and bars grow from: zero when it is on the scale.
        /// Otherwise they rest on the edge the axis starts at, so on a ranking axis (inverted, 1 to 5)
        /// rank 1 is the tallest column; an all-negative scale hangs them from its highest value.
        /// </summary>
        private static double BaselineFrac(double start, double end, bool log)
        {
            double lo = Math.Min(start, end), hi = Math.Max(start, end);
            if (log || lo > 0) return 0;
            return Frac(Math.Min(hi, 0.0), start, end, false);
        }

        /// <summary>
        /// Resolves the effective [min, max] bounds for a value axis, honouring explicit
        /// <see cref="Axis.Min"/>/<see cref="Axis.Max"/> and applying decade snapping and a
        /// positive floor for logarithmic axes.
        /// </summary>
        private static (double Min, double Max) ResolveYBounds(Axis axis, List<Series> seriesList,
            Stacking stacking = Stacking.None)
        {
            var (stackMin, stackMax) = (0.0, 0.0);
            if (stacking != Stacking.None && seriesList.Exists(IsStackable))
            {
                (stackMin, stackMax) = StackExtent(seriesList);
                if (stacking == Stacking.Percent)
                {
                    // Shares of the total: 0–100, extended to −100 only when there are negative shares.
                    bool negative = stackMin < 0, positive = stackMax > 0 || !negative;
                    double pLo = axis.Min ?? (IsLog(axis) ? 1 : negative ? -100 : 0);
                    double pHi = axis.Max ?? (positive ? 100 : 0);
                    return pHi > pLo ? (pLo, pHi) : (pLo, pLo + 1);
                }
            }

            if (IsLog(axis))
            {
                double lo = axis.Min ?? ComputeYMinPositive(seriesList);
                double hi = axis.Max ?? Math.Max(ComputeYMax(seriesList), stackMax);
                if (lo <= 0) lo = LogFloor;
                if (hi <= 0) hi = lo * 10;
                // Snap auto bounds outward to whole decades so ticks land on 1/10/100.
                if (!axis.Min.HasValue) lo = Math.Pow(10, Math.Floor(Math.Log10(lo)));
                if (!axis.Max.HasValue) hi = Math.Pow(10, Math.Ceiling(Math.Log10(hi)));
                if (hi <= lo) hi = lo * 10;
                return (lo, hi);
            }

            if (!axis.StartAtZero && !HasMarksFromZero(seriesList, stacking) && DataExtent(seriesList) is (double, double) data)
            {
                bool bars = seriesList.Exists(s => s.Type == ChartType.Column || s.Type == ChartType.Bar);
                var (from, to) = RoundOutward(axis.Min ?? data.Min, axis.Max ?? data.Max, axis.TickInterval, bars);
                from = axis.Min ?? from;
                to   = axis.Max ?? to;
                return to > from ? (from, to) : (from, from + 1);
            }

            double min = axis.Min ?? Math.Min(ComputeYMin(seriesList), stackMin);
            double max = axis.Max ?? Math.Max(ComputeYMax(seriesList), stackMax);
            if (Math.Abs(max - min) < double.Epsilon) max = min + 1;
            return (min, max);
        }

        /// <summary>True when a series has segments that start at zero, which must then be on the axis.</summary>
        private static bool HasMarksFromZero(List<Series> seriesList, Stacking stacking)
            => seriesList.Exists(s => s.Type == ChartType.Waterfall || (stacking != Stacking.None && IsStackable(s)));

        /// <summary>Lowest and highest value drawn, or <c>null</c> without any.</summary>
        private static (double Min, double Max)? DataExtent(List<Series> seriesList)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (var s in seriesList)
                foreach (double v in AxisValues(s))
                {
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
            return min <= max ? (min, max) : ((double, double)?)null;
        }

        /// <summary>
        /// Widens a range to the multiples of the tick step around it, so that the first and last tick
        /// are at the ends of the axis. A single value gets one step of room on either side. With
        /// <paramref name="bars"/>, the end the bars grow from stays clear of the data, so that the
        /// shortest bar has a length.
        /// </summary>
        private static (double Min, double Max) RoundOutward(double min, double max, double? interval, bool bars = false)
        {
            if (!(max > min))
            {
                double around = interval > 0 ? interval!.Value : NiceStep(Math.Abs(min) / 5);
                (min, max) = (min - around, min + around);
            }

            // Widening can make the axis choose a larger step, which needs widening again.
            double lo = min, hi = max, step = 0;
            for (int i = 0; i < 4; i++)
            {
                double next = interval > 0 ? interval!.Value : NiceStep((hi - lo) / 5);
                if (next == step) break;
                step = next;
                // The tolerance keeps an end that is already a multiple: 0.3 / 0.1 is just under 3.
                lo = Math.Floor(min / step + 1e-9) * step;
                hi = Math.Ceiling(max / step - 1e-9) * step;
            }
            if (bars && lo > 0 && min - lo < step * 1e-6) lo -= step;
            if (bars && hi < 0 && hi - max < step * 1e-6) hi += step;
            return (lo, hi);
        }

        /// <summary>
        /// Range of a numeric X axis (one without category labels), shared by the axis ticks, bubbles,
        /// plot bands/lines and annotations. Explicit <see cref="Axis.Min"/>/<see cref="Axis.Max"/> win;
        /// otherwise it covers the X values of every visible bubble series, or the point indices when
        /// the series are placed by index.
        /// </summary>
        private static (double Min, double Max) ResolveNumericXBounds(ChartOptions options)
        {
            var axis = options.XAxis;
            double min, max;
            double dataMin = double.MaxValue, dataMax = double.MinValue;
            foreach (var s in options.Series)
                if (s.Visible && s.Type == ChartType.Bubble)
                    foreach (var p in s.BubbleData)
                    {
                        if (p.X < dataMin) dataMin = p.X;
                        if (p.X > dataMax) dataMax = p.X;
                    }

            if (dataMin <= dataMax)
            {
                int cats = axis.Categories?.Count ?? 0;
                if (cats > 0 && !axis.Min.HasValue && !axis.Max.HasValue && dataMin >= 0 && dataMax <= cats - 1)
                    return (-0.5, cats - 0.5);   // X values are category indices: centre on the labels

                // Round outward to whole steps so the ticks reach both ends of the axis.
                double step = axis.TickInterval > 0 ? axis.TickInterval!.Value : NiceStep((dataMax - dataMin) / 5);
                if (dataMin == dataMax) { dataMin -= step; dataMax += step; }
                min = axis.Min ?? Math.Floor(dataMin / step) * step;
                max = axis.Max ?? Math.Ceiling(dataMax / step) * step;
            }
            else
            {
                // Lines and areas put the first and last point on the plot edges; columns and other
                // slot-based types centre each point in its slot.
                int points = 0;
                bool edgeToEdge = true;
                foreach (var s in options.Series)
                {
                    if (!s.Visible) continue;
                    if (points == 0)
                        edgeToEdge = s.Type == ChartType.Line || s.Type == ChartType.Spline || s.Type == ChartType.Area
                                  || s.Type == ChartType.Scatter || s.Type == ChartType.AreaRange;
                    points = Math.Max(points, Math.Max(s.Data.Count, Math.Max(s.RangeData.Count,
                             Math.Max(s.BoxPlotData.Count, s.OhlcData.Count))));
                }
                double lead = edgeToEdge && points > 1 ? 0 : 0.5;
                min = axis.Min ?? -lead;
                max = axis.Max ?? min + Math.Max(points - 1, 0) + 2 * lead;
            }
            return max - min > double.Epsilon ? (min, max) : (min, min + 1);
        }

        /// <summary>
        /// Generates tick values for a logarithmic axis: one per decade (…, 1, 10, 100, …), with
        /// intermediate 2·/5· ticks added when the axis spans only one or two decades so the scale
        /// isn't sparse.
        /// </summary>
        private static List<double> GenerateLogTicks(double min, double max)
        {
            var ticks = new List<double>();
            if (min <= 0) min = LogFloor;
            if (max <= min) max = min * 10;

            int startExp = (int)Math.Floor(Math.Log10(min));
            int endExp   = (int)Math.Ceiling(Math.Log10(max));
            int decades  = endExp - startExp;
            // Add 1-2-5 subdivisions for narrow ranges; decade-only for wide ranges.
            double[] mantissas = decades <= 2 ? new[] { 1.0, 2.0, 5.0 } : new[] { 1.0 };

            for (int exp = startExp; exp <= endExp; exp++)
            {
                double decade = Math.Pow(10, exp);
                foreach (double m in mantissas)
                {
                    double t = m * decade;
                    if (t < min * 0.999 || t > max * 1.001) continue;
                    ticks.Add(t);
                }
            }
            if (ticks.Count == 0) { ticks.Add(min); ticks.Add(max); }
            return ticks;
        }

        // Upper limit on linear ticks. Far more than can be read, but it keeps an interval that is
        // tiny compared with the range from producing millions of labels.
        private const int MaxLinearTicks = 1000;

        /// <summary>Tick values for a value axis: log decades, or multiples of the tick interval.</summary>
        private static List<double> AxisTicks(Axis axis, double min, double max)
            => IsLog(axis) ? GenerateLogTicks(min, max) : LinearTicks(min, max, axis.TickInterval);

        /// <summary>
        /// Multiples of <paramref name="interval"/> covering <paramref name="min"/>..<paramref name="max"/>.
        /// A readable step is chosen when no interval is given, or when the requested one would exceed
        /// <see cref="MaxLinearTicks"/>. Ticks are computed by index, so the loop always ends — also
        /// when the step is too small to change the value at double precision.
        /// </summary>
        private static List<double> LinearTicks(double min, double max, double? interval)
        {
            double step = interval > 0 ? interval!.Value : NiceStep((max - min) / 5);
            if (!((max - min) / step <= MaxLinearTicks)) step = NiceStep((max - min) / 5);

            double first = Math.Floor(min / step) * step;
            var ticks = new List<double>();
            for (int i = 0; i <= MaxLinearTicks + 1; i++)
            {
                double tick = first + i * step;
                if (!(tick <= max + step * 0.5)) break;
                if (Math.Abs(tick) < step * 1e-6) tick = 0;   // −0.6 + 3 × 0.2 is not exactly zero
                if (ticks.Count == 0 || tick > ticks[ticks.Count - 1]) ticks.Add(tick);
            }
            return ticks;
        }

        private static double NiceStep(double roughStep)
        {
            if (roughStep <= 0) return 1;
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(roughStep)));
            double residual = roughStep / magnitude;
            if (residual < 1.5) return 1 * magnitude;
            if (residual < 3.5) return 2 * magnitude;
            if (residual < 7.5) return 5 * magnitude;
            return 10 * magnitude;
        }

        private static string FormatTick(double v, System.Globalization.CultureInfo? culture = null)
        {
            var ci = culture ?? CultureInfo.InvariantCulture;
            if (Math.Abs(v) >= 1_000_000) return (v / 1_000_000).ToString("0.#", ci) + "M";
            if (Math.Abs(v) >= 1_000)     return (v / 1_000).ToString("0.#", ci) + "k";
            return v.ToString("0.##", ci);
        }

        /// <summary>
        /// Like <see cref="FormatTick"/> but without rounding the value away. An axis label states the
        /// exact value its tick is drawn at, so 1050 is "1.05k" and never the same text as 1100.
        /// </summary>
        private static string FormatExactTick(double v, System.Globalization.CultureInfo? culture)
        {
            var ci = culture ?? CultureInfo.InvariantCulture;
            double abs = Math.Abs(v);
            if (abs >= 1_000_000) return (v / 1_000_000).ToString("0.######", ci) + "M";
            if (abs >= 1_000)     return (v / 1_000).ToString("0.######", ci) + "k";
            if (abs > 0 && abs < 0.0001) return v.ToString("0.###E+0", ci);
            return v.ToString("0.######", ci);
        }

        // Matches "{value}" or "{value:<format>}" tokens inside a label template.
        private static readonly System.Text.RegularExpressions.Regex ValueTokenRegex =
            new System.Text.RegularExpressions.Regex(
                @"\{value(?::([^{}]*))?\}",
                System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// Applies a label template containing <c>{value}</c> tokens to <paramref name="v"/>.
        /// A bare <c>{value}</c> uses the compact abbreviated form (e.g. <c>1.5k</c>).
        /// A <c>{value:fmt}</c> token applies a standard .NET numeric format string
        /// (e.g. <c>N0</c>, <c>F2</c>, <c>C</c>, <c>0.00</c>) using
        /// <see cref="CultureInfo.InvariantCulture"/>, producing an exact, non-abbreviated number.
        /// </summary>
        /// <param name="template">The label template.</param>
        /// <param name="v">The value to insert.</param>
        /// <param name="culture">Culture for the number; null means invariant.</param>
        /// <param name="bare">How to write a bare <c>{value}</c>.</param>
        private static string ApplyValueTemplate(string template, double v, System.Globalization.CultureInfo? culture,
            Func<double, System.Globalization.CultureInfo?, string> bare)
        {
            var ci = culture ?? CultureInfo.InvariantCulture;
            return ValueTokenRegex.Replace(template, m =>
            {
                if (m.Groups[1].Success)
                {
                    string fmt = m.Groups[1].Value;
                    try { return v.ToString(fmt, ci); }
                    catch (FormatException) { return v.ToString(ci); }
                }
                return bare(v, culture);
            });
        }

        /// <summary>Tick label template of a value axis; percent stacking defaults to a "%" suffix.</summary>
        private static string? ValueTickFormat(ChartOptions options, Axis axis)
            => axis.LabelFormat
               ?? (options.Stacking == Stacking.Percent && ReferenceEquals(axis, options.YAxis) ? "{value}%" : null);

        private static string FormatAxisTick(double v, string? labelFormat, System.Globalization.CultureInfo? culture = null)
        {
            if (string.IsNullOrEmpty(labelFormat)) return FormatExactTick(v, culture);
            return ApplyValueTemplate(labelFormat!, v, culture, FormatExactTick);
        }

        /// <summary>
        /// Maps a DashStyle name to an SVG <c>stroke-dasharray</c> attribute snippet.
        /// Returns an empty string for "Solid" or unrecognised values.
        /// </summary>
        private static string BuildDashAttr(string? dashStyle)
        {
            if (string.IsNullOrEmpty(dashStyle)
                || string.Equals(dashStyle, "Solid", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            string upper = dashStyle.ToUpperInvariant();
            string array;
            if      (upper == "SHORTDASH")       array = "4,3";
            else if (upper == "SHORTDOT")        array = "1,3";
            else if (upper == "SHORTDASHDOT")    array = "4,3,1,3";
            else if (upper == "SHORTDASHDOTDOT") array = "4,3,1,3,1,3";
            else if (upper == "DOT")             array = "2,6";
            else if (upper == "DASH")            array = "8,6";
            else if (upper == "LONGDASH")        array = "16,6";
            else if (upper == "DASHDOT")         array = "8,6,2,6";
            else if (upper == "LONGDASHDOT")     array = "16,6,2,6";
            else if (upper == "LONGDASHDOTDOT")  array = "16,6,2,6,2,6";
            else return string.Empty;

            return $" stroke-dasharray=\"{array}\"";
        }

        // ------------------------------------------------------------------ Sprint 3 new renderers

        // ---- border / radius helper ----
        /// <summary>
        /// Returns SVG stroke and rx attributes for bar, column, and waterfall rectangles,
        /// driven by <see cref="Series.BorderColor"/>, <see cref="Series.BorderWidth"/>
        /// and <see cref="Series.BorderRadius"/>. When the theme opts into
        /// <see cref="ChartTheme.ModernStyle"/> and no explicit radius is set, a small default
        /// corner radius is applied for a softer look.
        /// </summary>
        private static string BuildRectBorderAttr(Series series, ChartOptions options)
        {
            int radius = ResolveBarRadius(series, options);
            string rx = radius > 0 ? $" rx=\"{radius}\"" : string.Empty;
            return rx + BuildRectStrokeAttr(series);
        }

        // Corner radius for bar-like rects: explicit Series.BorderRadius, else 3px under ModernStyle.
        private static int ResolveBarRadius(Series series, ChartOptions options)
            => series.BorderRadius > 0 ? series.BorderRadius : (options.Theme.ModernStyle ? 3 : 0);

        private static string BuildRectStrokeAttr(Series series)
            => series.BorderWidth > 0 && !string.IsNullOrEmpty(series.BorderColor)
                ? $" stroke=\"{Escape(series.BorderColor!)}\" stroke-width=\"{series.BorderWidth}\""
                : string.Empty;

        // ---- outer-end rounded bar shape ----

        /// <summary>The free (outer) end of a bar that receives rounded corners.</summary>
        private enum BarEnd { None, Top, Bottom, Left, Right }

        /// <summary>
        /// Builds a closed path for a bar rectangle whose two corners at <paramref name="end"/> are
        /// rounded by <paramref name="r"/> (clamped to the bar's size); the base end stays square.
        /// All variants share the same command sequence per end, so SMIL can interpolate <c>d</c>.
        /// </summary>
        private static string RoundedBarPath(double x, double y, double w, double h, double r, BarEnd end)
        {
            w = Math.Max(0, w);
            h = Math.Max(0, h);
            double x2 = x + w, y2 = y + h;
            switch (end)
            {
                case BarEnd.Top:
                    r = Math.Max(0, Math.Min(r, Math.Min(w / 2, h)));
                    return $"M{F(x)},{F(y2)} L{F(x)},{F(y + r)} A{F(r)},{F(r)} 0 0 1 {F(x + r)},{F(y)} L{F(x2 - r)},{F(y)} A{F(r)},{F(r)} 0 0 1 {F(x2)},{F(y + r)} L{F(x2)},{F(y2)} Z";
                case BarEnd.Bottom:
                    r = Math.Max(0, Math.Min(r, Math.Min(w / 2, h)));
                    return $"M{F(x)},{F(y)} L{F(x2)},{F(y)} L{F(x2)},{F(y2 - r)} A{F(r)},{F(r)} 0 0 1 {F(x2 - r)},{F(y2)} L{F(x + r)},{F(y2)} A{F(r)},{F(r)} 0 0 1 {F(x)},{F(y2 - r)} Z";
                case BarEnd.Right:
                    r = Math.Max(0, Math.Min(r, Math.Min(h / 2, w)));
                    return $"M{F(x)},{F(y)} L{F(x2 - r)},{F(y)} A{F(r)},{F(r)} 0 0 1 {F(x2)},{F(y + r)} L{F(x2)},{F(y2 - r)} A{F(r)},{F(r)} 0 0 1 {F(x2 - r)},{F(y2)} L{F(x)},{F(y2)} Z";
                case BarEnd.Left:
                    r = Math.Max(0, Math.Min(r, Math.Min(h / 2, w)));
                    return $"M{F(x2)},{F(y)} L{F(x2)},{F(y2)} L{F(x + r)},{F(y2)} A{F(r)},{F(r)} 0 0 1 {F(x)},{F(y2 - r)} L{F(x)},{F(y + r)} A{F(r)},{F(r)} 0 0 1 {F(x + r)},{F(y)} Z";
                default:
                    return $"M{F(x)},{F(y)} L{F(x2)},{F(y)} L{F(x2)},{F(y2)} L{F(x)},{F(y2)} Z";
            }
        }

        /// <summary>
        /// Emits one Column/Bar shape. With a corner radius and an outer <paramref name="end"/> it is a
        /// path rounded only at that end; otherwise a plain square rect. When <paramref name="animate"/>
        /// is set the shape grows from the (fromX, fromY, fromW, fromH) geometry to its final geometry.
        /// </summary>
        private static void AppendBarShape(StringBuilder sb, string indent, string clipId,
            double x, double y, double w, double h, BarEnd end,
            string fill, string fillOpacity, string extraAttrs, Series series, ChartOptions options,
            bool animate, double fromX, double fromY, double fromW, double fromH,
            string dur, string easing)
        {
            int radius = ResolveBarRadius(series, options);
            string stroke = BuildRectStrokeAttr(series);
            string paint = $"fill=\"{fill}\" fill-opacity=\"{fillOpacity}\"{extraAttrs}{stroke}";

            if (radius > 0 && end != BarEnd.None)
            {
                string dTo = RoundedBarPath(x, y, w, h, radius, end);
                if (animate)
                {
                    string dFrom = RoundedBarPath(fromX, fromY, fromW, fromH, radius, end);
                    sb.AppendLine($"{indent}<path clip-path=\"url(#{clipId})\" d=\"{dFrom}\" {paint}>");
                    sb.AppendLine($"{indent}  <animate attributeName=\"d\" from=\"{dFrom}\" to=\"{dTo}\" dur=\"{dur}\" fill=\"freeze\"{easing}/>");
                    sb.AppendLine($"{indent}</path>");
                }
                else
                {
                    sb.AppendLine($"{indent}<path clip-path=\"url(#{clipId})\" d=\"{dTo}\" {paint}/>");
                }
                return;
            }

            if (animate)
            {
                sb.AppendLine($"{indent}<rect clip-path=\"url(#{clipId})\" x=\"{F(fromX)}\" y=\"{F(fromY)}\" width=\"{F(fromW)}\" height=\"{F(fromH)}\" {paint}>");
                AppendGrowAnimate(sb, indent, "width",  fromW, w, dur, easing);
                AppendGrowAnimate(sb, indent, "height", fromH, h, dur, easing);
                AppendGrowAnimate(sb, indent, "x",      fromX, x, dur, easing);
                AppendGrowAnimate(sb, indent, "y",      fromY, y, dur, easing);
                sb.AppendLine($"{indent}</rect>");
            }
            else
            {
                sb.AppendLine($"{indent}<rect clip-path=\"url(#{clipId})\" x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(h)}\" {paint}/>");
            }
        }

        private static void AppendGrowAnimate(StringBuilder sb, string indent, string attr,
            double from, double to, string dur, string easing)
        {
            string f = F(from), t = F(to);
            if (f != t)
                sb.AppendLine($"{indent}  <animate attributeName=\"{attr}\" from=\"{f}\" to=\"{t}\" dur=\"{dur}\" fill=\"freeze\"{easing}/>");
        }

        /// <summary>
        /// True when no later series of the same stack adds a segment in the same direction at
        /// <paramref name="index"/> — i.e. this segment is the stack's outer end.
        /// </summary>
        private static bool IsOuterStackSegment(ChartOptions options, Series series,
            int index, bool positive)
        {
            bool after = false;
            foreach (var s in options.Series)
            {
                if (!InSameStack(options, s, series)) continue;
                if (s == series) { after = true; continue; }
                if (!after || index >= s.Data.Count || !s.Data[index].HasValue) continue;
                double v = s.Data[index]!.Value;
                if (positive ? v > 0 : v < 0) return false;
            }
            return true;
        }

        // True when the colour is a plain 6-digit hex string (e.g. "#7CB5EC"); gradient helpers
        // that call ChartColor.Lighten require this form and fall back to a flat fill otherwise.
        private static bool IsHex6(string? c) => !string.IsNullOrEmpty(c) && c!.Length == 7 && c[0] == '#';

        // Per-bar colour for a ColorByPoint series: the custom palette when given, else the theme
        // palette, cycling by data index. null when per-point colouring does not apply.
        private static string? PointColorFor(Series series, ChartOptions options, int index)
        {
            if (!series.ColorByPoint) return null;
            if (series.PointColors.Count > 0) return series.PointColors[index % series.PointColors.Count];
            var palette = options.Theme.Colors;
            return palette.Length > 0 ? palette[index % palette.Length] : null;
        }

        // Modern-style bar/column fill: when the theme opts into ModernStyle and the colour is a
        // plain hex, emits a subtle sheen gradient (a lightened tint fading to the base colour) and
        // returns its url(); otherwise returns <paramref name="plainFill"/> unchanged. The gradient
        // is geometry-only so it renders identically in Static, Animated and Interactive modes.
        private static string ModernBarFill(StringBuilder sb, ChartOptions options, string color,
            string plainFill, string gradId, bool horizontal)
        {
            if (!options.Theme.ModernStyle || !IsHex6(color))
                return plainFill;

            string light = ChartColor.Lighten(color, 0.22);
            string x2 = horizontal ? "1" : "0";
            string y2 = horizontal ? "0" : "1";
            sb.AppendLine($"  <linearGradient id=\"{Escape(gradId)}\" x1=\"0\" y1=\"0\" x2=\"{x2}\" y2=\"{y2}\">");
            sb.AppendLine($"    <stop offset=\"0\" stop-color=\"{Escape(light)}\"/>");
            sb.AppendLine($"    <stop offset=\"1\" stop-color=\"{Escape(color)}\"/>");
            sb.AppendLine("  </linearGradient>");
            return $"url(#{gradId})";
        }

        // Emits a subtle soft drop-shadow filter used for modern-style bar/column elevation.
        // feDropShadow is a single geometry-only primitive so it renders in every mode.
        private static void AppendSoftShadowFilter(StringBuilder sb, string filterId)
        {
            sb.AppendLine($"  <filter id=\"{Escape(filterId)}\" x=\"-20%\" y=\"-20%\" width=\"140%\" height=\"140%\">");
            sb.AppendLine("    <feDropShadow dx=\"0\" dy=\"1\" stdDeviation=\"1.5\" flood-color=\"#000000\" flood-opacity=\"0.22\"/>");
            sb.AppendLine("  </filter>");
        }

        // Emits a modern vertical hover-highlight band centred on a category slot (full plot height).
        // No-op unless ModernStyle + interactive mode + tooltips are enabled.
        private static void AppendHoverBandV(StringBuilder layer, ChartOptions options,
            double xCenter, double slotWidth, int plotHeight)
        {
            if (slotWidth <= 0 || !options.Theme.ModernStyle || !options.Tooltip.Enabled
                || options.RenderMode == SvgMode.Static) return;
            layer.AppendLine($"    <rect class=\"hover-band\" x=\"{F(xCenter - slotWidth / 2.0)}\" y=\"{PaddingTop}\" width=\"{F(slotWidth)}\" height=\"{plotHeight}\" rx=\"6\" fill=\"{ApplyAlpha(options.Theme.TextColor, 0.10)}\"/>");
        }

        // Modern horizontal hover-highlight band centred on a category row (full plot width) — for
        // horizontal bar / Gantt charts. No-op unless ModernStyle + interactive mode + tooltips are on.
        private static void AppendHoverBandH(StringBuilder layer, ChartOptions options,
            double yCenter, double slotHeight, int plotWidth)
        {
            if (slotHeight <= 0 || !options.Theme.ModernStyle || !options.Tooltip.Enabled
                || options.RenderMode == SvgMode.Static) return;
            layer.AppendLine($"    <rect class=\"hover-band\" x=\"{PaddingLeft}\" y=\"{F(yCenter - slotHeight / 2.0)}\" width=\"{plotWidth}\" height=\"{F(slotHeight)}\" rx=\"6\" fill=\"{ApplyAlpha(options.Theme.TextColor, 0.10)}\"/>");
        }

        // ------------------------------------------------------------------ gradient / pattern defs

        /// <summary>
        /// Emits a <c>&lt;defs&gt;</c> block containing the gradient or pattern definition for
        /// <paramref name="fill"/> under the id <paramref name="id"/>, so shapes can reference it
        /// via <c>fill="url(#id)"</c>.
        /// </summary>
        private static void AppendFillDef(StringBuilder sb, Models.SeriesFill fill, string id)
        {
            sb.AppendLine("  <defs>");
            switch (fill.Kind)
            {
                case Models.SeriesFillKind.LinearGradient:
                {
                    // Convert angle (degrees) into x1/y1→x2/y2 on the unit square. 90° = top→bottom.
                    double rad = fill.Angle * Math.PI / 180.0;
                    double dx = Math.Cos(rad), dy = Math.Sin(rad);
                    double x1 = 0.5 - dx / 2.0, y1 = 0.5 - dy / 2.0;
                    double x2 = 0.5 + dx / 2.0, y2 = 0.5 + dy / 2.0;
                    sb.AppendLine($"    <linearGradient id=\"{Escape(id)}\" x1=\"{Ratio(x1)}\" y1=\"{Ratio(y1)}\" x2=\"{Ratio(x2)}\" y2=\"{Ratio(y2)}\">");
                    AppendGradientStops(sb, fill);
                    sb.AppendLine("    </linearGradient>");
                    break;
                }
                case Models.SeriesFillKind.RadialGradient:
                {
                    sb.AppendLine($"    <radialGradient id=\"{Escape(id)}\" cx=\"0.5\" cy=\"0.5\" r=\"0.5\">");
                    AppendGradientStops(sb, fill);
                    sb.AppendLine("    </radialGradient>");
                    break;
                }
                case Models.SeriesFillKind.Pattern:
                {
                    double s  = fill.PatternSize > 0 ? fill.PatternSize : 8;
                    string fg = Escape(fill.PatternForeground);
                    sb.AppendLine($"    <pattern id=\"{Escape(id)}\" patternUnits=\"userSpaceOnUse\" width=\"{F(s)}\" height=\"{F(s)}\">");
                    if (!string.IsNullOrEmpty(fill.PatternBackground))
                        sb.AppendLine($"      <rect width=\"{F(s)}\" height=\"{F(s)}\" fill=\"{Escape(fill.PatternBackground!)}\"/>");
                    double sw = Math.Max(1.0, s / 8.0);
                    switch (fill.Pattern)
                    {
                        case Models.PatternKind.Dots:
                            sb.AppendLine($"      <circle cx=\"{F(s / 2)}\" cy=\"{F(s / 2)}\" r=\"{F(s / 5)}\" fill=\"{fg}\"/>");
                            break;
                        case Models.PatternKind.HorizontalLines:
                            sb.AppendLine($"      <line x1=\"0\" y1=\"{F(s / 2)}\" x2=\"{F(s)}\" y2=\"{F(s / 2)}\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            break;
                        case Models.PatternKind.VerticalLines:
                            sb.AppendLine($"      <line x1=\"{F(s / 2)}\" y1=\"0\" x2=\"{F(s / 2)}\" y2=\"{F(s)}\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            break;
                        case Models.PatternKind.Grid:
                            sb.AppendLine($"      <line x1=\"0\" y1=\"{F(s / 2)}\" x2=\"{F(s)}\" y2=\"{F(s / 2)}\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            sb.AppendLine($"      <line x1=\"{F(s / 2)}\" y1=\"0\" x2=\"{F(s / 2)}\" y2=\"{F(s)}\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            break;
                        case Models.PatternKind.CrossHatch:
                            sb.AppendLine($"      <path d=\"M0,0 L{F(s)},{F(s)}\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            sb.AppendLine($"      <path d=\"M{F(s)},0 L0,{F(s)}\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            break;
                        case Models.PatternKind.DiagonalLines:
                        default:
                            sb.AppendLine($"      <path d=\"M0,{F(s)} L{F(s)},0\" stroke=\"{fg}\" stroke-width=\"{F(sw)}\"/>");
                            break;
                    }
                    sb.AppendLine("    </pattern>");
                    break;
                }
            }
            sb.AppendLine("  </defs>");
        }

        private static void AppendGradientStops(StringBuilder sb, Models.SeriesFill fill)
        {
            if (fill.Stops.Count == 0)
            {
                sb.AppendLine("      <stop offset=\"0\" stop-color=\"#000000\"/>");
                return;
            }
            foreach (var stop in fill.Stops)
            {
                string op = stop.Opacity < 1.0
                    ? $" stop-opacity=\"{Ratio(stop.Opacity)}\""
                    : string.Empty;
                sb.AppendLine($"      <stop offset=\"{Ratio(stop.Offset)}\" stop-color=\"{Escape(stop.Color)}\"{op}/>");
            }
        }

        private static void AppendStackedBarSeries(StringBuilder sb, Series series, int si,
            string color, ChartOptions options, int svgWidth, int svgHeight,
            int plotWidth, int plotHeight, double yMin, double yMax, string clipId, StringBuilder tooltipLayer)
        {
            int n = series.Data.Count;
            if (n == 0) return;

            bool log = IsLog(AxisOf(options, series));
            var segments = StackSegments(options, series);

            bool hasCats = options.XAxis.Categories?.Count > 0;
            int catCount = hasCats ? options.XAxis.Categories!.Count : n;
            double groupH = (double)plotHeight / catCount;
            double barH   = Math.Min(groupH * 0.8, MaxBarThickness);
            double barPad = (groupH - barH) / 2.0;

            bool   animated = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string dur      = animated ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty;
            string easing   = animated ? SmilEasing(options.Animation.Easing) : string.Empty;

            for (int i = 0; i < n; i++)
            {
                if (segments[i] is null) continue;
                var (baseV, v) = segments[i]!.Value;

                double fromX = PaddingLeft + BarFrac(baseV,     yMin, yMax, log) * plotWidth;
                double toX   = PaddingLeft + BarFrac(baseV + v, yMin, yMax, log) * plotWidth;
                double barX  = Math.Min(fromX, toX);
                double barW  = Math.Abs(toX - fromX);
                double barY  = PaddingTop + groupH * i + barPad;

                // Round only the outermost segment of the stack, and only at its free end.
                BarEnd barEnd = IsOuterStackSegment(options, series, i, v >= 0)
                    ? (toX >= fromX ? BarEnd.Right : BarEnd.Left)
                    : BarEnd.None;
                AppendBarShape(sb, "  ", clipId, barX, barY, barW, barH, barEnd,
                    Escape(color), "0.85", string.Empty, series, options,
                    animated, fromX, barY, 0, barH, dur, easing);

                if (series.DataLabel.Enabled && barW > 18)
                    AppendSegmentDataLabel(sb, barX + barW / 2, barY + barH / 2 + 4 + series.DataLabel.VerticalOffset.GetValueOrDefault(),
                        vertical: false, barX, barX + barW, FormatDataLabel(v, series.DataLabel.FormatString, options.DisplayCulture),
                        series.DataLabel.TextColor ?? options.Theme.TextColor, series.DataLabel.BackgroundColor, series.DataLabel.TextFontSize);

                if (options.RenderMode != SvgMode.Static)
                {
                    BeginDataPoint(tooltipLayer, options, i, series.Data[i]!.Value, series.Name, CategoryLabel(options, i), color,
                        barX + barW / 2, barY + barH / 2, TooltipValue(v, options));
                    AppendHoverBandH(tooltipLayer, options, PaddingTop + groupH * i + groupH / 2.0, groupH, plotWidth);
                    tooltipLayer.AppendLine($"    <rect x=\"{F(barX)}\" y=\"{F(barY)}\" width=\"{F(barW)}\" height=\"{F(barH)}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, barX + barW / 2, barY + barH / 2, series.Name, v, svgWidth, svgHeight, options, color);
                    tooltipLayer.AppendLine($"  </g>");
                }
            }
        }

        private static void AppendStackedColumnSeries(StringBuilder sb, Series series, int si,
            string color, ChartOptions options, int svgWidth, int svgHeight,
            int plotWidth, int plotHeight, double yMin, double yMax, string clipId, StringBuilder tooltipLayer)
        {
            int n = series.Data.Count;
            if (n == 0) return;

            bool log = IsLog(AxisOf(options, series));
            var segments = StackSegments(options, series);

            // Columns on the primary and the secondary axis are different scales, so they form two
            // stacks side by side.
            int axisIndex = AxisIndexOf(options, series);
            bool twoStacks = options.Series.Exists(s =>
                s.Visible && s.Type == ChartType.Column && AxisIndexOf(options, s) != axisIndex);
            int stacks = twoStacks ? 2 : 1;

            bool hasCats = options.XAxis.Categories?.Count > 0;
            int catCount = hasCats ? options.XAxis.Categories!.Count : n;
            double groupWidth = (double)plotWidth / catCount;
            double barWidth   = Math.Min(groupWidth * 0.8 / stacks, MaxBarThickness);
            double barPadding = (groupWidth - barWidth * stacks) / 2.0 + (twoStacks ? barWidth * axisIndex : 0);

            bool   animated = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string dur      = animated ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty;
            string easing   = animated ? SmilEasing(options.Animation.Easing) : string.Empty;

            for (int i = 0; i < n; i++)
            {
                if (segments[i] is null) continue;
                var (baseV, v) = segments[i]!.Value;

                double x     = PaddingLeft + groupWidth * i + barPadding;
                double fromY = PaddingTop + plotHeight - BarFrac(baseV,     yMin, yMax, log) * plotHeight;
                double toY   = PaddingTop + plotHeight - BarFrac(baseV + v, yMin, yMax, log) * plotHeight;
                double y     = Math.Min(fromY, toY);
                double barH  = Math.Abs(toY - fromY);

                // Shape in sb (no data-point wrapper)
                // Round only the outermost segment of the stack, and only at its free end.
                BarEnd colEnd = IsOuterStackSegment(options, series, i, v >= 0)
                    ? (toY <= fromY ? BarEnd.Top : BarEnd.Bottom)
                    : BarEnd.None;
                AppendBarShape(sb, "  ", clipId, x, y, barWidth, barH, colEnd,
                    Escape(color), "0.85", string.Empty, series, options,
                    animated, x, fromY, barWidth, 0, dur, easing);

                if (series.DataLabel.Enabled && barH > 12)
                    AppendSegmentDataLabel(sb, x + barWidth / 2, y + barH / 2 + 4 + series.DataLabel.VerticalOffset.GetValueOrDefault(),
                        vertical: true, y, y + barH, FormatDataLabel(v, series.DataLabel.FormatString, options.DisplayCulture),
                        series.DataLabel.TextColor ?? options.Theme.TextColor, series.DataLabel.BackgroundColor, series.DataLabel.TextFontSize);

                // Tooltip in overlay (always on top of all stacked bars)
                if (options.RenderMode != SvgMode.Static)
                {
                    BeginDataPoint(tooltipLayer, options, i, series.Data[i]!.Value, series.Name, CategoryLabel(options, i), color,
                        x + barWidth / 2, y - 8, TooltipValue(v, options));
                    AppendHoverBandV(tooltipLayer, options, PaddingLeft + groupWidth * i + groupWidth / 2.0, groupWidth, plotHeight);
                    tooltipLayer.AppendLine($"  <rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(barWidth)}\" height=\"{F(barH)}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, x + barWidth / 2, y - 8, series.Name, v, svgWidth, svgHeight, options,
                        color, PaddingTop, PaddingTop + plotHeight);
                    tooltipLayer.AppendLine($"  </g>");
                }
            }
        }

        // ------------------------------------------------------------------ data-label helpers

        private static void AppendDataLabel(StringBuilder sb, double x, double y, string text,
            string fill = ChartColor.GraphiteGray, string? bgColor = null, int? fontSize = null)
        {
            // An explicit size is floored at MinDataLabelFontPx for readability.
            if (fontSize.HasValue) fontSize = Math.Max(MinDataLabelFontPx, fontSize.Value);
            double fs = fontSize ?? 11;   // effective font size (matches the .data-label CSS default)

            if (!string.IsNullOrEmpty(bgColor))
            {
                // Background pill dimensions scale with the font size
                double bw = TextLength(text) * fs * 0.62 + 10;  // estimated text width + 5 px padding each side
                double bh = fs * 1.5;                       // ~cap-height + descenders + padding
                double bx = x - bw / 2;
                double by = y - fs * 1.05;                  // anchor above baseline
                sb.AppendLine($"  <rect x=\"{F(bx)}\" y=\"{F(by)}\" width=\"{F(bw)}\" height=\"{F(bh)}\" rx=\"3\" fill=\"{Escape(bgColor)}\"/>");
            }

            // Always put fill in the inline style so it wins over the CSS class rule
            // (CSS specificity beats SVG presentation attributes, but loses to inline styles).
            // font-size is appended only when overriding the default from the CSS.
            string style = fontSize.HasValue
                ? $"fill:{Escape(fill)};font-size:{fontSize}px"
                : $"fill:{Escape(fill)}";
            sb.AppendLine($"  <text x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"middle\" class=\"data-label\" style=\"{style}\">{Escape(text)}</text>");

            // Record the footprint so movable labels resolved later can steer clear of it.
            _labelIndex?.AddBox(DataLabelBox(x, y, text, fs, !string.IsNullOrEmpty(bgColor)));
        }

        // ------------------------------------------------------------------ data-label collision avoidance
        //
        // Inside AppendSeries every cartesian data label is queued instead of written: the renderer
        // emits a placeholder comment in the label's own series group together with an ordered list
        // of candidate positions. Line series also register their segments and markers as obstacles.
        // Once all series have rendered, ResolvePendingDataLabels places bar/column labels first
        // (they can only slide within their own segment), then point labels, each taking the first
        // candidate that hits no placed label, marker or line, and swaps the placeholder for the real
        // label. The placeholder keeps the label inside its series <g>, so interactive legend
        // toggling still hides it together with its series. Labels emitted directly through
        // AppendDataLabel (pie, heatmap, …) are recorded as fixed obstacles.

        private struct LabelBox
        {
            public double X1, Y1, X2, Y2;
            public LabelBox(double x1, double y1, double x2, double y2) { X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; }
            public double OverlapArea(LabelBox o)
            {
                double w = Math.Min(X2, o.X2) - Math.Max(X1, o.X1);
                double h = Math.Min(Y2, o.Y2) - Math.Max(Y1, o.Y1);
                return w > 0 && h > 0 ? w * h : 0;
            }
        }

        private struct LineObstacle
        {
            public double X1, Y1, X2, Y2, HalfWidth;
        }

        private sealed class PendingDataLabel
        {
            public int Priority, Order;
            public List<(double x, double y)> Candidates = new List<(double x, double y)>();
            public string Text = string.Empty, Fill = string.Empty;
            public string? BgColor;
            public int? FontSize;
        }

        /// <summary>
        /// Uniform-grid spatial index over placed label/marker boxes and line segments, so scoring a
        /// candidate position only inspects obstacles in the grid cells it touches instead of every
        /// obstacle in the chart (which made dense labelled charts quadratic).
        /// </summary>
        private sealed class LabelSpatialIndex
        {
            private const double CellPx = 32.0;
            private readonly List<LabelBox>     _boxes = new List<LabelBox>();
            private readonly List<LineObstacle> _lines = new List<LineObstacle>();
            private readonly Dictionary<long, List<int>> _boxCells  = new Dictionary<long, List<int>>();
            private readonly Dictionary<long, List<int>> _lineCells = new Dictionary<long, List<int>>();
            // Per-item "last query that counted me" stamps — de-duplicates items spanning several cells.
            private readonly List<int> _boxStamp  = new List<int>();
            private readonly List<int> _lineStamp = new List<int>();
            private int _query;

            private static int Cell(double v) => (int)Math.Floor(v / CellPx);
            private static long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

            private static void Insert(Dictionary<long, List<int>> cells, int item,
                double x1, double y1, double x2, double y2)
            {
                int cx1 = Cell(x1), cx2 = Cell(x2), cy1 = Cell(y1), cy2 = Cell(y2);
                for (int cx = cx1; cx <= cx2; cx++)
                    for (int cy = cy1; cy <= cy2; cy++)
                    {
                        long k = Key(cx, cy);
                        if (!cells.TryGetValue(k, out var list)) cells[k] = list = new List<int>(4);
                        list.Add(item);
                    }
            }

            public void AddBox(LabelBox b)
            {
                int id = _boxes.Count;
                _boxes.Add(b);
                _boxStamp.Add(0);
                Insert(_boxCells, id, b.X1, b.Y1, b.X2, b.Y2);
            }

            public void AddLine(LineObstacle l)
            {
                int id = _lines.Count;
                _lines.Add(l);
                _lineStamp.Add(0);
                Insert(_lineCells, id,
                    Math.Min(l.X1, l.X2) - l.HalfWidth, Math.Min(l.Y1, l.Y2) - l.HalfWidth,
                    Math.Max(l.X1, l.X2) + l.HalfWidth, Math.Max(l.Y1, l.Y2) + l.HalfWidth);
            }

            /// <summary>Overlap area with placed boxes plus <paramref name="lineWeight"/> × length of line inside.</summary>
            public double Cost(LabelBox box, double lineWeight)
            {
                int q = ++_query;
                double cost = 0;
                int cx1 = Cell(box.X1), cx2 = Cell(box.X2), cy1 = Cell(box.Y1), cy2 = Cell(box.Y2);
                for (int cx = cx1; cx <= cx2; cx++)
                    for (int cy = cy1; cy <= cy2; cy++)
                    {
                        long k = Key(cx, cy);
                        if (_boxCells.TryGetValue(k, out var bl))
                            foreach (int id in bl)
                                if (_boxStamp[id] != q) { _boxStamp[id] = q; cost += box.OverlapArea(_boxes[id]); }
                        if (_lineCells.TryGetValue(k, out var ll))
                            foreach (int id in ll)
                                if (_lineStamp[id] != q) { _lineStamp[id] = q; cost += SegmentLengthInBox(_lines[id], box) * lineWeight; }
                    }
                return cost;
            }
        }

        // Per-render label state; [ThreadStatic] keeps concurrent renders isolated (see PaddingLeft).
        // Both stay null when no visible series shows data labels, so no obstacle bookkeeping is done.
        [ThreadStatic] private static LabelSpatialIndex? _labelIndex;
        [ThreadStatic] private static List<PendingDataLabel>? _pendingLabels;
        [ThreadStatic] private static int _labelRegionStart;   // sb offset where queued placeholders may appear

        private const string LabelTokenPrefix = "<!--tf-dl-";
        private const string LabelTokenSuffix = "-->";

        private const int LabelPriorityBar   = 0;   // constrained to its own bar segment — placed first
        private const int LabelPriorityPoint = 1;   // free to move around its marker — placed after

        private static double DataLabelFontPx(int? fontSize)
            => fontSize.HasValue ? Math.Max(MinDataLabelFontPx, fontSize.Value) : 11;

        // Estimated bounding box of a middle-anchored label whose baseline sits at y.
        private static LabelBox DataLabelBox(double x, double y, string text, double fs, bool hasBg)
        {
            const double gap = 2.0;   // keep a hair of space between neighbouring labels / lines
            double halfW = (TextLength(text) * fs * (hasBg ? 0.62 : 0.6) + (hasBg ? 10 : 0)) / 2 + gap;
            double top   = y - fs * (hasBg ? 1.05 : 0.9) - gap;
            double bot   = y + fs * (hasBg ? 0.45 : 0.25) + gap;
            return new LabelBox(x - halfW, top, x + halfW, bot);
        }

        /// <summary>
        /// Starts collision-aware label layout for one render. Does nothing (zero overhead) when no
        /// visible series shows data labels.
        /// </summary>
        private static void BeginDataLabelLayout(ChartOptions options, StringBuilder sb)
        {
            _labelIndex    = null;
            _pendingLabels = null;
            if (!options.Series.Exists(s => s.Visible && s.DataLabel.Enabled)) return;
            _labelIndex       = new LabelSpatialIndex();
            _pendingLabels    = new List<PendingDataLabel>();
            _labelRegionStart = sb.Length;
        }

        /// <summary>Registers a rendered polyline (line/spline series) that data labels should avoid.</summary>
        private static void RegisterLineObstacle(List<(double x, double y, double value)> pts, double lineWidth)
        {
            var index = _labelIndex;
            if (index == null) return;
            double hw = lineWidth / 2.0 + 1.0;
            for (int i = 1; i < pts.Count; i++)
                index.AddLine(new LineObstacle { X1 = pts[i - 1].x, Y1 = pts[i - 1].y, X2 = pts[i].x, Y2 = pts[i].y, HalfWidth = hw });
        }

        /// <summary>Registers a point marker (circle of radius r) that data labels should avoid.</summary>
        private static void RegisterMarkerObstacle(double x, double y, double r)
            => _labelIndex?.AddBox(new LabelBox(x - r - 1, y - r - 1, x + r + 1, y + r + 1));

        private static void QueueDataLabel(StringBuilder sb, List<(double x, double y)> candidates, int priority,
            string text, string fill, string? bgColor, int? fontSize)
        {
            if (_pendingLabels == null)
            {
                AppendDataLabel(sb, candidates[0].x, candidates[0].y, text, fill, bgColor, fontSize);
                return;
            }
            int order = _pendingLabels.Count;
            _pendingLabels.Add(new PendingDataLabel
            {
                Priority = priority, Order = order, Candidates = candidates,
                Text = text, Fill = fill, BgColor = bgColor, FontSize = fontSize,
            });
            sb.Append(LabelTokenPrefix).Append(order).AppendLine(LabelTokenSuffix);
        }

        /// <summary>
        /// Queues a label for a point marker (line/spline). Preferred spot is <paramref name="preferredY"/>
        /// (above the marker); alternatives are below, a second tier above/below, then right/left.
        /// </summary>
        private static void AppendMovableDataLabel(StringBuilder sb, double anchorX, double anchorY,
            double preferredY, double markerRadius, string text, string fill, string? bgColor, int? fontSize)
        {
            double fs    = DataLabelFontPx(fontSize);
            double halfW = DataLabelBox(0, 0, text, fs, !string.IsNullOrEmpty(bgColor)).X2;
            double r     = Math.Max(markerRadius, 3);
            double below = anchorY + r + fs + 3;
            var candidates = new List<(double x, double y)>
            {
                (anchorX, preferredY),
                (anchorX, below),
                (anchorX, preferredY - fs - 4),
                (anchorX, below + fs + 4),
                (anchorX + r + 4 + halfW, anchorY + fs * 0.35),
                (anchorX - r - 4 - halfW, anchorY + fs * 0.35),
            };
            QueueDataLabel(sb, candidates, LabelPriorityPoint, text, fill, bgColor, fontSize);
        }

        /// <summary>
        /// Queues a label that lives inside a bar/column segment. It prefers (x, y) and may slide along
        /// the segment's long axis — between <paramref name="segStart"/> and <paramref name="segEnd"/>
        /// (Y for vertical columns, X for horizontal bars) — as long as it stays fully inside.
        /// </summary>
        private static void AppendSegmentDataLabel(StringBuilder sb, double x, double y, bool vertical,
            double segStart, double segEnd, string text, string fill, string? bgColor, int? fontSize)
        {
            double fs  = DataLabelFontPx(fontSize);
            var    box = DataLabelBox(0, 0, text, fs, !string.IsNullOrEmpty(bgColor));
            double lo  = Math.Min(segStart, segEnd), hi = Math.Max(segStart, segEnd);
            // Allowed range of the label's reference coordinate (baseline Y, or centre X).
            double min = vertical ? lo - box.Y1 : lo - box.X1;
            double max = vertical ? hi - box.Y2 : hi - box.X2;
            double pref = vertical ? y : x;

            var candidates = new List<(double x, double y)> { (x, y) };
            const double stepPx = 3.0;
            for (double d = stepPx; d <= hi - lo; d += stepPx)
            {
                foreach (double c in new[] { pref - d, pref + d })
                    if (c >= min && c <= max)
                        candidates.Add(vertical ? (x, c) : (c, y));
            }
            QueueDataLabel(sb, candidates, LabelPriorityBar, text, fill, bgColor, fontSize);
        }

        /// <summary>
        /// Queues a label that sits just outside the free end of a column (above it). Alternatives are
        /// a second tier further out, then just inside the column top when it is tall enough.
        /// </summary>
        private static void AppendColumnTopDataLabel(StringBuilder sb, double x, double y, double barTop,
            double barHeight, string text, string fill, string? bgColor, int? fontSize)
        {
            double fs = DataLabelFontPx(fontSize);
            var candidates = new List<(double x, double y)> { (x, y), (x, y - fs - 4) };
            if (barHeight > fs + 8) candidates.Add((x, barTop + fs + 3));
            QueueDataLabel(sb, candidates, LabelPriorityBar, text, fill, bgColor, fontSize);
        }

        /// <summary>
        /// Queues a label just past the free end of a horizontal bar, or just inside that end when there
        /// is no room outside. <paramref name="centerY"/> is the middle of the bar.
        /// </summary>
        private static void AppendBarEndDataLabel(StringBuilder sb, double endX, bool growsRight,
            double barWidth, double centerY, string text, string fill, string? bgColor, int? fontSize)
        {
            double fs     = DataLabelFontPx(fontSize);
            double halfW  = DataLabelBox(0, 0, text, fs, !string.IsNullOrEmpty(bgColor)).X2;
            double offset = (growsRight ? 1 : -1) * (halfW + 4);
            double y      = centerY + fs * 0.35;
            var candidates = new List<(double x, double y)> { (endX + offset, y) };
            if (barWidth > 2 * halfW + 8) candidates.Add((endX - offset, y));
            QueueDataLabel(sb, candidates, LabelPriorityBar, text, fill, bgColor, fontSize);
        }

        // Length of segment s that falls inside box b (expanded by the stroke half-width), via
        // Liang–Barsky clipping; 0 when the segment misses the box. Allocation-free: it runs for
        // every candidate × nearby segment.
        private static double SegmentLengthInBox(LineObstacle s, LabelBox b)
        {
            double bx1 = b.X1 - s.HalfWidth, bx2 = b.X2 + s.HalfWidth;
            double by1 = b.Y1 - s.HalfWidth, by2 = b.Y2 + s.HalfWidth;
            double dx = s.X2 - s.X1, dy = s.Y2 - s.Y1;
            double t0 = 0, t1 = 1;
            if (!ClipEdge(-dx, s.X1 - bx1, ref t0, ref t1)) return 0;
            if (!ClipEdge( dx, bx2 - s.X1, ref t0, ref t1)) return 0;
            if (!ClipEdge(-dy, s.Y1 - by1, ref t0, ref t1)) return 0;
            if (!ClipEdge( dy, by2 - s.Y1, ref t0, ref t1)) return 0;
            return (t1 - t0) * Math.Sqrt(dx * dx + dy * dy);
        }

        // One Liang–Barsky edge test; false when the segment lies entirely outside this edge.
        private static bool ClipEdge(double p, double q, ref double t0, ref double t1)
        {
            if (p == 0) return q >= 0;
            double r = q / p;
            if (p < 0) { if (r > t0) t0 = r; }
            else       { if (r < t1) t1 = r; }
            return t0 <= t1;
        }

        private static void ResolvePendingDataLabels(StringBuilder sb, int plotWidth, int plotHeight)
        {
            var pending = _pendingLabels;
            var index   = _labelIndex;
            _pendingLabels = null;   // any later label is placed immediately
            _labelIndex    = null;
            if (pending == null || index == null || pending.Count == 0) return;

            double left = PaddingLeft, right = PaddingLeft + plotWidth;
            double top  = PaddingTop,  bottom = PaddingTop + plotHeight;

            // Choose positions: bar labels first (least freedom), then point labels, in render order.
            var markup = new string[pending.Count];
            var lbl    = new StringBuilder(160);
            _labelIndex = index;   // let AppendDataLabel record each placed label in the index
            pending.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Order.CompareTo(b.Order));
            foreach (var p in pending)
            {
                double fs   = DataLabelFontPx(p.FontSize);
                bool  hasBg = !string.IsNullOrEmpty(p.BgColor);

                (double x, double y) best = p.Candidates[0];
                double bestCost = double.MaxValue;
                foreach (var c in p.Candidates)
                {
                    var box = DataLabelBox(c.x, c.y, p.Text, fs, hasBg);
                    // A line through the text hurts legibility about as much as a label overlap.
                    double cost = index.Cost(box, fs);
                    // Strongly discourage leaving the plot area.
                    if (box.X1 < left || box.X2 > right || box.Y1 < top || box.Y2 > bottom) cost += 1e6;
                    if (cost < bestCost) { bestCost = cost; best = c; }
                    if (cost == 0) break;   // candidates are ordered by preference
                }

                lbl.Clear();
                AppendDataLabel(lbl, best.x, best.y, p.Text, p.Fill, p.BgColor, p.FontSize);   // also records its box
                markup[p.Order] = lbl.ToString();
            }
            _labelIndex = null;

            // Swap every placeholder for its label in a single pass over the series region
            // (one Replace per label rescanned the whole document — quadratic on big charts).
            int start = _labelRegionStart;
            string region = sb.ToString(start, sb.Length - start);
            sb.Length = start;
            int pos = 0;
            while (true)
            {
                int at = region.IndexOf(LabelTokenPrefix, pos, StringComparison.Ordinal);
                if (at < 0) break;
                int numStart = at + LabelTokenPrefix.Length;
                int numEnd   = region.IndexOf(LabelTokenSuffix, numStart, StringComparison.Ordinal);
                if (numEnd < 0) break;
                int id = 0;
                for (int i = numStart; i < numEnd; i++) id = id * 10 + (region[i] - '0');

                sb.Append(region, pos, at - pos);
                sb.Append(markup[id]);
                pos = numEnd + LabelTokenSuffix.Length;
                // The placeholder line's own newline is replaced by the label's AppendLine newline.
                if (string.CompareOrdinal(region, pos, Environment.NewLine, 0, Environment.NewLine.Length) == 0)
                    pos += Environment.NewLine.Length;
            }
            sb.Append(region, pos, region.Length - pos);
        }

        private static string FormatDataLabel(double v, string? format, CultureInfo? culture)
        {
            if (string.IsNullOrEmpty(format)) return FormatTick(v, culture);
            return ApplyValueTemplate(format!, v, culture, FormatTick);
        }

        // ------------------------------------------------------------------ stacking helpers

        private static bool IsStackable(Series s)
            => s.Type == ChartType.Column || s.Type == ChartType.Bar || s.Type == ChartType.Area;

        /// <summary>
        /// Lowest negative and highest positive stack total over all categories. Each chart type forms
        /// its own stack; positive and negative values stack away from zero independently.
        /// </summary>
        private static (double Min, double Max) StackExtent(List<Series> seriesList)
        {
            double min = 0, max = 0;
            foreach (var type in new[] { ChartType.Column, ChartType.Bar, ChartType.Area })
            {
                var stack = seriesList.FindAll(s => s.Visible && s.Type == type);
                int points = 0;
                foreach (var s in stack) points = Math.Max(points, s.Data.Count);
                for (int i = 0; i < points; i++)
                {
                    double positive = 0, negative = 0;
                    foreach (var s in stack)
                    {
                        if (i >= s.Data.Count || !s.Data[i].HasValue) continue;
                        double v = s.Data[i]!.Value;
                        if (v >= 0) positive += v; else negative += v;
                    }
                    min = Math.Min(min, negative);
                    max = Math.Max(max, positive);
                }
            }
            return (min, max);
        }

        /// <summary>
        /// For each point of a stacked series: the value its segment starts at and the amount it adds
        /// (a share of the category total for percent stacking). Null where the point has no value.
        /// </summary>
        private static (double Base, double Value)?[] StackSegments(ChartOptions options, Series series)
        {
            var stack = options.Series.FindAll(s => InSameStack(options, s, series));
            var segments = new (double Base, double Value)?[series.Data.Count];
            for (int i = 0; i < segments.Length; i++)
            {
                if (!series.Data[i].HasValue) continue;

                double scale = 1;
                if (options.Stacking == Stacking.Percent)
                {
                    double total = 0;
                    foreach (var s in stack)
                        if (i < s.Data.Count && s.Data[i].HasValue) total += Math.Abs(s.Data[i]!.Value);
                    if (total > 0) scale = 100 / total;
                }

                double value = series.Data[i]!.Value * scale;
                double from  = 0;
                foreach (var s in stack)
                {
                    if (s == series) break;
                    if (i >= s.Data.Count || !s.Data[i].HasValue) continue;
                    double below = s.Data[i]!.Value * scale;
                    if (value >= 0 ? below >= 0 : below < 0) from += below;
                }
                segments[i] = (from, value);
            }
            return segments;
        }

        private static bool InSameStack(ChartOptions options, Series a, Series b)
            => a.Visible && a.Type == b.Type && AxisIndexOf(options, a) == AxisIndexOf(options, b);

        /// <summary>
        /// Axis fraction of a bar edge. A logarithmic axis cannot show zero or less, so such an edge
        /// sits at the lowest value of the scale.
        /// </summary>
        private static double BarFrac(double value, double start, double end, bool log)
            => Frac(log && value <= 0 ? Math.Min(start, end) : value, start, end, log);

    }
}
