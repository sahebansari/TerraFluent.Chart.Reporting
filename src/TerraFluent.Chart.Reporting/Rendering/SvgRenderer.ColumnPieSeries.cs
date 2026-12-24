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
        private static void AppendColumnSeries(StringBuilder sb, Series series, string color,
            ChartOptions options, XScale xScale, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            double yMin, double yMax, string clipId, StringBuilder tooltipLayer,
            string? fillPaint = null)
        {
            int n = series.Data.Count;
            if (n == 0) return;

            string barFill = fillPaint ?? Escape(color);
            string barOp   = fillPaint != null ? Ratio(series.Fill?.Opacity ?? 1.0) : "0.85";

            // Count Column series only for grouping (Bar is horizontal — separate renderer)
            int colSeriesCount = 0;
            int colSeriesIndex = 0;
            for (int k = 0; k < options.Series.Count; k++)
            {
                var s = options.Series[k];
                if (s.Type == ChartType.Column && s.Visible)
                {
                    if (s == series) colSeriesIndex = colSeriesCount;
                    colSeriesCount++;
                }
            }

            var at = xScale.Slots(series, n);
            double groupWidth = at.Width;
            int colGroupCount = Math.Max(colSeriesCount, 1);
            double barWidth = Math.Min(groupWidth * 0.8 / colGroupCount, MaxBarThickness);
            double barPadding = (groupWidth - barWidth * colGroupCount) / 2.0;
            bool yLog = IsLog(AxisOf(options, series));

            // Per-bar colours (ColorByPoint) apply when no custom fill or zones override the colour.
            bool byPoint = fillPaint == null && series.Zones.Count == 0 && series.ColorByPoint;

            // Modern sheen gradient (opt-in) applies when no custom fill/zones override the colour.
            if (fillPaint == null && series.Zones.Count == 0 && !byPoint)
                barFill = ModernBarFill(sb, options, color, barFill, $"{clipId}-mcol-{colSeriesIndex}", horizontal: false);

            // Modern soft-shadow elevation (opt-in).
            string barShadow = options.Theme.ModernStyle ? $" filter=\"url(#{clipId}-shadow)\"" : string.Empty;

            for (int i = 0; i < n; i++)
            {
                if (series.Data[i] is null || !at.Has(i)) continue;
                double v = series.Data[i]!.Value;
                double vFrac    = BarFrac(v, yMin, yMax, yLog);
                double zeroFrac = BaselineFrac(yMin, yMax, yLog);
                double barH = Math.Abs((vFrac - zeroFrac) * plotHeight);
                double x = at.Left(i) + barPadding + barWidth * colSeriesIndex;
                double y = PaddingTop + plotHeight - Math.Max(vFrac, zeroFrac) * plotHeight;

                // Plain group — tooltip hit-area lives in tooltipLayer, not here
                sb.AppendLine($"  <g>");

                // Threshold colouring: when zones are set, each bar is painted by its value's zone.
                // Otherwise ColorByPoint gives each bar its own colour (with its own sheen gradient).
                string pointColor  = color;
                string thisBarFill = barFill;
                if (series.Zones.Count > 0)
                    thisBarFill = Escape(ZoneColorFor(series.Zones, v, color));
                else if (byPoint && PointColorFor(series, options, i) is string pc)
                {
                    pointColor  = pc;
                    thisBarFill = ModernBarFill(sb, options, pc, Escape(pc), $"{clipId}-mcol-{colSeriesIndex}-p{i}", horizontal: false);
                }

                // Only the free end of the column is rounded: the top when it rises above the
                // baseline, the bottom when it hangs below it.
                bool cAnim   = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
                double baseY = PaddingTop + plotHeight - zeroFrac * plotHeight;
                AppendBarShape(sb, "    ", clipId, x, y, barWidth, barH,
                    vFrac >= zeroFrac ? BarEnd.Top : BarEnd.Bottom,
                    thisBarFill, barOp, barShadow, series, options,
                    cAnim, x, baseY, barWidth, 0,
                    cAnim ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty,
                    cAnim ? SmilEasing(options.Animation.Easing) : string.Empty);

                sb.AppendLine($"  </g>");

                if (series.DataLabel.Enabled)
                    AppendColumnTopDataLabel(sb, x + barWidth / 2, y - 4 + series.DataLabel.VerticalOffset.GetValueOrDefault(), y, barH,
                        FormatDataLabel(v, series.DataLabel.FormatString, options.DisplayCulture),
                        series.DataLabel.TextColor ?? options.Theme.TextColor, series.DataLabel.BackgroundColor, series.DataLabel.TextFontSize);

                // Tooltip hit-area group goes to overlay so it's always on top
                if (options.RenderMode != SvgMode.Static)
                {
                    BeginDataPoint(tooltipLayer, options, i, v, series.Name, at.Label(i), pointColor, x + barWidth / 2, y - 10, extraAttr: at.Attribute(i));
                    AppendHoverBandV(tooltipLayer, options, at.Center(i), groupWidth, plotHeight);
                    tooltipLayer.AppendLine($"    <rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(barWidth)}\" height=\"{F(barH)}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, x + barWidth / 2, y - 10, series.Name, at.Label(i), at.IsContinuous, v, svgWidth, svgHeight, options,
                        pointColor, PaddingTop, PaddingTop + plotHeight);
                    tooltipLayer.AppendLine($"  </g>");
                }
            }
        }

        private static void AppendPieSeries(StringBuilder sb, Series series,
            ChartOptions options, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            StringBuilder tooltipLayer)
        {
            double total = 0;
            foreach (var v in series.Data) if (v.HasValue && v.Value > 0) total += v.Value;
            if (total <= 0) return;

            double cx     = PaddingLeft + plotWidth / 2.0;
            double cy     = PaddingTop + plotHeight / 2.0;
            double radius = Math.Min(plotWidth, plotHeight) / 2.0 * 0.8;
            double angle  = -Math.PI / 2;

            bool   animated = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string pdur     = Ratio(options.Animation.Duration.TotalSeconds) + "s";
            string pease    = SmilEasing(options.Animation.Easing);

            double holePercent = Math.Max(0.0, Math.Min(0.99, series.DonutHolePercent));
            double holeR       = radius * holePercent;

            // Modern style widens the inter-slice separator and rounds its joins for a crisper look.
            string pieStrokeW = options.Theme.ModernStyle ? "3" : "2";
            string pieJoin    = options.Theme.ModernStyle ? " stroke-linejoin=\"round\"" : string.Empty;

            // Deferred label data: collected in phase 1, rendered in phase 4 so labels sit above
            // the animated cover circle and are not hidden during the sweep.
            var labels = new List<(double lx, double ly, string text,
                                   bool hasConn,
                                   double ex, double ey, double cpx, double cpy, double enx, double eny)>();

            // ── Phase 1: slice paths (static — cover circle provides the animation) ──────
            for (int i = 0; i < series.Data.Count; i++)
            {
                if (!series.Data[i].HasValue || series.Data[i]!.Value <= 0) continue;
                double v        = series.Data[i]!.Value;
                double slice    = v / total * 2 * Math.PI;
                double endAngle = angle + slice;

                double x1 = cx + radius * Math.Cos(angle);
                double y1 = cy + radius * Math.Sin(angle);
                double x2 = cx + radius * Math.Cos(endAngle);
                double y2 = cy + radius * Math.Sin(endAngle);
                int largeArc = slice > Math.PI ? 1 : 0;

                string color = options.Theme.Colors[i % options.Theme.Colors.Length];
                string label = options.XAxis.Categories?.Count > i
                    ? options.XAxis.Categories[i] : $"Slice {i + 1}";

                string piePathD = $"M{cx.ToString("F2", CultureInfo.InvariantCulture)},{cy.ToString("F2", CultureInfo.InvariantCulture)}" +
                                  $" L{x1.ToString("F2", CultureInfo.InvariantCulture)},{y1.ToString("F2", CultureInfo.InvariantCulture)}" +
                                  $" A{radius.ToString("F2", CultureInfo.InvariantCulture)},{radius.ToString("F2", CultureInfo.InvariantCulture)}" +
                                  $" 0 {largeArc},1 {x2.ToString("F2", CultureInfo.InvariantCulture)},{y2.ToString("F2", CultureInfo.InvariantCulture)} Z";

                sb.AppendLine($"  <path d=\"{piePathD}\" fill=\"{Escape(color)}\" stroke=\"{Escape(options.ResolvedBackgroundColor)}\" stroke-width=\"{pieStrokeW}\"{pieJoin}/>");

                // Tooltip hit-area goes to overlay layer so it's always on top of all slices
                if (options.RenderMode != SvgMode.Static)
                {
                    double midAngle = angle + slice / 2;
                    double tx = cx + radius * 0.65 * Math.Cos(midAngle);
                    double ty = cy + radius * 0.65 * Math.Sin(midAngle);
                    BeginDataPoint(tooltipLayer, options, i, v, series.Name, label, color, tx, ty);
                    tooltipLayer.AppendLine($"    <path d=\"{piePathD}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, tx, ty, label, label, false, v, svgWidth, svgHeight, options, color);
                    tooltipLayer.AppendLine($"  </g>");
                }

                // Collect data-label info for deferred rendering (phase 4)
                if (series.DataLabel.Enabled)
                {
                    double labelFrac = series.DataLabel.RadiusFraction ?? 0.7;
                    double labelR    = radius * labelFrac;
                    double midA      = angle + slice / 2;
                    double lx = cx + labelR * Math.Cos(midA);
                    double ly = cy + labelR * Math.Sin(midA) + series.DataLabel.VerticalOffset.GetValueOrDefault();
                    string labelText = FormatDataLabel(v / total * 100, series.DataLabel.FormatString ?? "{value}%", options.DisplayCulture);

                    bool hasConn = false;
                    double ex = 0, ey = 0, cpx = 0, cpy = 0, enx = 0, eny = 0;
                    if (labelFrac > 1.0)
                    {
                        ex = cx + radius * Math.Cos(midA);
                        ey = cy + radius * Math.Sin(midA);
                        // Straight leader from the slice edge to a bend point, then a 5px
                        // horizontal run into the label. cpx/cpy hold the bend point.
                        double dir     = Math.Cos(midA) >= 0 ? 1.0 : -1.0;
                        double fs      = series.DataLabel.TextFontSize ?? 10;
                        double halfW   = TextLength(labelText) * fs * 0.30;   // approx half the label text width
                        const double gutter  = 4.0;   // small gap between the leader end and the label text
                        const double bendLen = 5.0;   // length of the horizontal bend at the end
                        enx = lx - dir * (halfW + gutter);
                        eny = ly;
                        cpx = enx - dir * bendLen;
                        cpy = eny;
                        double sdx = cpx - ex, sdy = cpy - ey;
                        if (Math.Sqrt(sdx * sdx + sdy * sdy) > 2.0)
                            hasConn = true;
                    }
                    labels.Add((lx, ly, labelText, hasConn, ex, ey, cpx, cpy, enx, eny));
                }

                angle = endAngle;
            }

            // ── Phase 2: clockwise reveal cover ──────────────────────────────────────────
            // Technique: a thick-stroke circle in the background colour sits on top of all
            // slices. stroke-dashoffset animates 0 → circumference so the stroke "wipes away"
            // clockwise from 12 o'clock, revealing the underlying slices progressively.
            if (animated)
            {
                // The stroke covers exactly the ring between the hole edge and the outer radius.
                // For a solid pie holeR=0, so the stroke covers center-to-outer-edge.
                double strokeR = (holeR + radius) / 2.0;
                double strokeW = radius - holeR + 2.0;   // +2 px prevents 1-px aliasing seams
                double circ    = 2.0 * Math.PI * strokeR;
                string bgColor = Escape(options.ResolvedBackgroundColor);

                sb.AppendLine($"  <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(strokeR)}\" fill=\"none\"");
                sb.AppendLine($"          stroke=\"{bgColor}\" stroke-width=\"{F(strokeW)}\"");
                sb.AppendLine($"          stroke-dasharray=\"{F(circ)} {F(circ)}\" stroke-dashoffset=\"0\"");
                sb.AppendLine($"          transform=\"rotate(-90 {F(cx)} {F(cy)})\">");
                sb.AppendLine($"    <animate attributeName=\"stroke-dashoffset\" from=\"{F(circ * 2.0)}\" to=\"{F(circ)}\"");
                sb.AppendLine($"             dur=\"{pdur}\" fill=\"freeze\"{pease}/>");
                sb.AppendLine($"  </circle>");
            }

            // ── Phase 3: donut hole (always on top, never hidden by cover) ───────────────
            if (holePercent > 0)
            {
                sb.AppendLine($"  <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(holeR)}\" fill=\"{Escape(options.ResolvedBackgroundColor)}\" stroke=\"none\"/>");

                // ── Phase 3b: center label ────────────────────────────────────────────────
                var dc = series.DonutCenter;
                if (dc.Enabled)
                {
                    // Main value: custom text or auto-formatted sum of all slice values
                    string valueText = !string.IsNullOrEmpty(dc.CustomText)
                        ? dc.CustomText!
                        : FormatTick(total, options.DisplayCulture);

                    // Auto-scale font sizes based on hole radius so text always fits
                    int valueFontSize = dc.ValueFontSize > 0
                        ? dc.ValueFontSize
                        : Math.Max(12, (int)(holeR * 0.38));
                    int titleFontSize = dc.CaptionFontSize > 0
                        ? dc.CaptionFontSize
                        : Math.Max(10, (int)(holeR * 0.22));

                    string valueColor = Escape(dc.TextColor ?? options.Theme.TextColor);
                    string titleColor = Escape(dc.TitleTextColor ?? options.Theme.TextColor);

                    bool hasTitle = !string.IsNullOrEmpty(dc.CenterTitle);

                    if (hasTitle)
                    {
                        // Two-line layout — vertically centre the pair around cy
                        double gap   = 4.0;
                        double titleCy = cy - (gap + valueFontSize) / 2.0;
                        double valueCy = cy + (gap + titleFontSize) / 2.0;

                        sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(titleCy)}\" text-anchor=\"middle\" dominant-baseline=\"central\"");
                        sb.AppendLine($"        font-size=\"{titleFontSize}\" fill=\"{titleColor}\" opacity=\"0.65\">{Escape(dc.CenterTitle!)}</text>");
                        sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(valueCy)}\" text-anchor=\"middle\" dominant-baseline=\"central\"");
                        sb.AppendLine($"        font-size=\"{valueFontSize}\" font-weight=\"bold\" fill=\"{valueColor}\">{Escape(valueText)}</text>");
                    }
                    else
                    {
                        // Single-line — centred directly on cy
                        sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(cy)}\" text-anchor=\"middle\" dominant-baseline=\"central\"");
                        sb.AppendLine($"        font-size=\"{valueFontSize}\" font-weight=\"bold\" fill=\"{valueColor}\">{Escape(valueText)}</text>");
                    }
                }
            }

            // ── Phase 4: data labels — rendered last so they sit above the cover circle ──
            foreach (var (lx, ly, text, hasConn, ex, ey, cpx, cpy, enx, eny) in labels)
            {
                if (hasConn)
                    sb.AppendLine($"  <path d=\"M{F(ex)},{F(ey)} L{F(cpx)},{F(cpy)} L{F(enx)},{F(eny)}\" fill=\"none\" stroke=\"{Escape(options.Theme.TextColor)}\" stroke-width=\"0.9\" opacity=\"0.5\"/>");

                AppendDataLabel(sb, lx, ly, text,
                    series.DataLabel.TextColor ?? options.Theme.TextColor,
                    series.DataLabel.BackgroundColor,
                    series.DataLabel.TextFontSize);
            }
        }

        private static void AppendStackedAreaSeries(StringBuilder sb, Series series, int si,
            string color, ChartOptions options, XScale xScale, int svgWidth, int svgHeight,
            int plotWidth, int plotHeight, double yMin, double yMax, string clipId, StringBuilder tooltipLayer)
        {
            int n = series.Data.Count;
            if (n == 0) return;

            bool log = IsLog(AxisOf(options, series));
            var segments = StackSegments(options, series);

            var at = xScale.Points(series, n);

            var upper = new List<(double x, double y, double val, int index)>();
            var lower = new List<(double x, double y)>();

            for (int i = 0; i < n; i++)
            {
                if (segments[i] is null || !at.Has(i)) continue;
                var (baseV, v) = segments[i]!.Value;

                double px      = at.Center(i);
                double upperY  = PaddingTop + plotHeight - BarFrac(baseV + v, yMin, yMax, log) * plotHeight;
                double lowerY  = PaddingTop + plotHeight - BarFrac(baseV,     yMin, yMax, log) * plotHeight;
                upper.Add((px, upperY, v, i));
                lower.Add((px, lowerY));
            }
            if (upper.Count == 0) return;

            // Fill polygon: upper line → lower line reversed
            var fill = new StringBuilder();
            fill.Append($"M{F(upper[0].x)},{F(upper[0].y)}");
            for (int i = 1; i < upper.Count; i++) fill.Append($" L{F(upper[i].x)},{F(upper[i].y)}");
            for (int i = lower.Count - 1; i >= 0; i--) fill.Append($" L{F(lower[i].x)},{F(lower[i].y)}");
            fill.Append(" Z");

            // Upper stroke line
            var line = new StringBuilder();
            line.Append($"M{F(upper[0].x)},{F(upper[0].y)}");
            for (int i = 1; i < upper.Count; i++) line.Append($" L{F(upper[i].x)},{F(upper[i].y)}");

            bool anim  = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string aDur  = anim ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty;
            string aEase = anim ? SmilEasing(options.Animation.Easing) : string.Empty;

            if (anim)
            {
                sb.AppendLine($"  <path clip-path=\"url(#{clipId})\" d=\"{fill}\" fill=\"{Escape(color)}\" fill-opacity=\"0\" stroke=\"none\">");
                sb.AppendLine($"    <animate attributeName=\"fill-opacity\" from=\"0\" to=\"{Ratio(series.FillOpacity ?? 0.7)}\" dur=\"{aDur}\" fill=\"freeze\"{aEase}/>");
                sb.AppendLine($"  </path>");
                sb.AppendLine($"  <path clip-path=\"url(#{clipId})\" d=\"{line}\" fill=\"none\" stroke=\"{Escape(color)}\" stroke-width=\"2\" pathLength=\"1\" stroke-dasharray=\"1\" stroke-dashoffset=\"1\">");
                sb.AppendLine($"    <animate attributeName=\"stroke-dashoffset\" from=\"1\" to=\"0\" dur=\"{aDur}\" fill=\"freeze\"{aEase}/>");
                sb.AppendLine($"  </path>");
            }
            else
            {
                sb.AppendLine($"  <path clip-path=\"url(#{clipId})\" d=\"{fill}\" fill=\"{Escape(color)}\" fill-opacity=\"{Ratio(series.FillOpacity ?? 0.7)}\" stroke=\"none\"/>");
                sb.AppendLine($"  <path clip-path=\"url(#{clipId})\" d=\"{line}\" fill=\"none\" stroke=\"{Escape(color)}\" stroke-width=\"2\"/>");
            }

            // Tooltips at upper boundary points
            int areaMarkerR = series.MarkerSize ?? 4;
            double stackedAreaPB = PaddingTop + plotHeight;
            foreach (var (px, py, val, i) in upper)
            {
                AppendDataPoint(sb, tooltipLayer, px, py, color, series.Name, val, svgWidth, svgHeight, options, series.MarkerEnabled, areaMarkerR, options.ResolvedBackgroundColor, PaddingTop, stackedAreaPB, i, at.Label(i), series.MarkerSymbol, rawValue: series.Data[i], xAttr: at.Attribute(i));
            }
        }

        // ------------------------------------------------------------------ Sprint 5 new series renderers

        /// <summary>
        /// Marks which waterfall points are totals (drawn from zero) rather than steps.
        /// Full spec: used exactly as provided. Empty: the last point is the running total.
        /// The first point is an absolute starting bar (0→value), never an auto-total — a total at
        /// index 0 has nothing accumulated yet so it would collapse to zero height and vanish.
        /// </summary>
        private static bool[] WaterfallTotalFlags(Series series)
        {
            int n = series.Data.Count;
            bool[] totals = new bool[n];
            if (series.WaterfallTotals.Count >= n)
            {
                for (int i = 0; i < n; i++) totals[i] = series.WaterfallTotals[i];
            }
            else if (series.WaterfallTotals.Count == 0)
            {
                if (n > 1) totals[n - 1] = true;
            }
            else
            {
                // Partial spec: copy provided flags; keep the last as a total for a coherent shape.
                for (int i = 0; i < series.WaterfallTotals.Count; i++) totals[i] = series.WaterfallTotals[i];
                totals[n - 1] = true;
            }
            return totals;
        }

        private static void AppendWaterfallSeries(StringBuilder sb, Series series, string color,
            ChartOptions options, XScale xScale, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            double yMin, double yMax, string clipId, StringBuilder tooltipLayer)
        {
            int n = series.Data.Count;
            if (n == 0) return;

            bool log = IsLog(AxisOf(options, series));
            bool[] totals = WaterfallTotalFlags(series);

            var at = xScale.Slots(series, n);
            double groupW = at.Width;
            double barPad = groupW * 0.15;
            double barW   = groupW - barPad * 2;

            string colorIncr = options.Theme.PositiveColor;
            string colorDecr = options.Theme.NegativeColor;

            bool   animated = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string dur      = animated ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty;
            string aEasing  = animated ? SmilEasing(options.Animation.Easing) : string.Empty;

            double cumulative = 0;
            double prevEndPx  = PaddingTop + plotHeight; // running total after the previous bar
            double prevRight  = double.NaN;              // where that bar's slot ends

            for (int i = 0; i < n; i++)
            {
                if (series.Data[i] is null) continue;
                double v      = series.Data[i]!.Value;
                // A total spans zero to the running total; a step spans the running total before and after it.
                double from = totals[i] ? 0 : cumulative;
                double to   = totals[i] ? cumulative : cumulative + v;

                double yFrom = PaddingTop + plotHeight - BarFrac(from, yMin, yMax, log) * plotHeight;
                double yTo   = PaddingTop + plotHeight - BarFrac(to,   yMin, yMax, log) * plotHeight;
                double bH    = Math.Abs(yTo - yFrom);
                double yRect = Math.Min(yFrom, yTo);

                if (!at.Has(i))
                {
                    // Nowhere to draw it, but the running total includes it.
                    prevEndPx = yTo;
                    if (!totals[i]) cumulative += v;
                    continue;
                }
                double x = at.Left(i) + barPad;

                string barColor = totals[i] ? color : (v >= 0 ? colorIncr : colorDecr);

                // Connector line at the running total the previous bar ended on
                if (i > 0)
                {
                    // Points placed by X can be further apart than one slot; the line spans the distance.
                    double lineX = xScale.IsContinuous && prevRight < x - barPad ? prevRight : x - barPad;
                    sb.AppendLine($"  <line x1=\"{F(lineX)}\" y1=\"{F(prevEndPx)}\" x2=\"{F(x + barW + barPad)}\" y2=\"{F(prevEndPx)}\" stroke=\"{Escape(options.Theme.GridLineColor)}\" stroke-width=\"1\" stroke-dasharray=\"2,2\"/>");
                }

                sb.AppendLine($"  <g>");
                if (animated)
                {
                    double baseYPx = PaddingTop + plotHeight;
                    sb.AppendLine($"    <rect clip-path=\"url(#{clipId})\" x=\"{F(x)}\" y=\"{F(baseYPx)}\" width=\"{F(barW)}\" height=\"0\" fill=\"{Escape(barColor)}\" fill-opacity=\"0.85\"{BuildRectBorderAttr(series, options)}>");
                    sb.AppendLine($"      <animate attributeName=\"height\" from=\"0\" to=\"{F(bH)}\" dur=\"{dur}\" fill=\"freeze\"{aEasing}/>");
                    sb.AppendLine($"      <animate attributeName=\"y\" from=\"{F(baseYPx)}\" to=\"{F(yRect)}\" dur=\"{dur}\" fill=\"freeze\"{aEasing}/>");
                    sb.AppendLine($"    </rect>");
                }
                else
                {
                    sb.AppendLine($"    <rect clip-path=\"url(#{clipId})\" x=\"{F(x)}\" y=\"{F(yRect)}\" width=\"{F(barW)}\" height=\"{F(bH)}\" fill=\"{Escape(barColor)}\" fill-opacity=\"0.85\"{BuildRectBorderAttr(series, options)}/>");
                }
                sb.AppendLine($"  </g>");

                if (options.RenderMode != SvgMode.Static)
                {
                    BeginDataPoint(tooltipLayer, options, i, v, series.Name, at.Label(i), barColor, x + barW / 2, yRect - 8, extraAttr: at.Attribute(i));
                    AppendHoverBandV(tooltipLayer, options, at.Center(i), groupW, plotHeight);
                    tooltipLayer.AppendLine($"    <rect x=\"{F(x)}\" y=\"{F(yRect)}\" width=\"{F(barW)}\" height=\"{F(bH)}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, x + barW / 2, yRect - 8, series.Name, at.Label(i), at.IsContinuous, v, svgWidth, svgHeight, options, barColor);
                    tooltipLayer.AppendLine($"  </g>");
                }

                prevEndPx = yTo;
                prevRight = x + barW + barPad;
                if (!totals[i]) cumulative += v;
            }
        }

    }
}
