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
        private static void AppendGaugeSeries(StringBuilder sb, Series series,
            ChartOptions options, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            StringBuilder tooltipLayer)
        {
            if (series.Data.Count == 0 || !series.Data[0].HasValue) return;

            double value    = series.Data[0]!.Value;
            var gaugeAxis   = series.YAxisIndex == 1 && options.YAxis2 != null ? options.YAxis2 : options.YAxis;
            double gMin     = gaugeAxis.Min ?? 0;
            double gMax     = gaugeAxis.Max ?? 100;
            if (Math.Abs(gMax - gMin) < double.Epsilon) gMax = gMin + 1;

            double cx     = PaddingLeft + plotWidth / 2.0;
            double cy     = PaddingTop  + plotHeight * 0.75;
            double radius = Math.Min(plotWidth, plotHeight) * 0.42;
            double inner  = radius * 0.60;

            double midR  = (radius + inner) / 2.0;   // stroke centre radius
            double ringW = radius - inner;            // stroke width = ring thickness

            double frac = Math.Max(0, Math.Min(1, (value - gMin) / (gMax - gMin)));

            // Semi-circle track path: left (180°) → right (0°) clockwise through the top
            string trackPath = $"M{F(cx - midR)},{F(cy)} A{F(midR)},{F(midR)} 0 1,1 {F(cx + midR)},{F(cy)}";

            // ── Background track ─────────────────────────────────────────────────────────
            string trackColor = options.Theme.GridLineColor;
            sb.AppendLine($"  <path d=\"{trackPath}\" fill=\"none\" stroke=\"{Escape(trackColor)}\"");
            sb.AppendLine($"        stroke-width=\"{F(ringW)}\" stroke-linecap=\"butt\"/>");

            // ── Value arc ────────────────────────────────────────────────────────────────
            string c = series.Color ?? options.Theme.Colors[0];

            if (frac > 0.001)
            {
                bool animated = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
                string pdur   = Ratio(options.Animation.Duration.TotalSeconds) + "s";
                string pease  = SmilEasing(options.Animation.Easing);

                if (animated)
                {
                    // Sweep-in animation: stroke-dashoffset from frac (hidden) → 0 (fully drawn).
                    // With pathLength="1" and stroke-dasharray="frac 1":
                    //   dashoffset=frac → gap covers entire visible path (arc hidden)
                    //   dashoffset=0    → dash covers first frac of path  (arc fully visible)
                    sb.AppendLine($"  <path d=\"{trackPath}\" fill=\"none\" stroke=\"{Escape(c)}\"");
                    sb.AppendLine($"        stroke-width=\"{F(ringW)}\" stroke-linecap=\"butt\"");
                    sb.AppendLine($"        pathLength=\"1\" stroke-dasharray=\"{Ratio(frac)} 2\" stroke-dashoffset=\"{Ratio(frac)}\">");
                    sb.AppendLine($"    <animate attributeName=\"stroke-dashoffset\" from=\"{Ratio(frac)}\" to=\"0\"");
                    sb.AppendLine($"             dur=\"{pdur}\" fill=\"freeze\"{pease}/>");
                    sb.AppendLine($"  </path>");
                }
                else
                {
                    sb.AppendLine($"  <path d=\"{trackPath}\" fill=\"none\" stroke=\"{Escape(c)}\"");
                    sb.AppendLine($"        stroke-width=\"{F(ringW)}\" stroke-linecap=\"butt\"");
                    sb.AppendLine($"        pathLength=\"1\" stroke-dasharray=\"{Ratio(frac)} 2\"/>");
                }
            }

            // ── Off-scale indicator ──────────────────────────────────────────────────────
            // frac is clamped to [0,1]; when the true value is out of range, mark the
            // exceeded end so the arc is not misread as sitting exactly at the limit.
            double gOff = Math.Max(7.0, ringW * 0.55);
            if (value > gMax)
                AppendOffScaleMarker(sb, cx + midR + 4 + gOff, cy, 1, 0, gOff, Escape(c),
                    Escape($"Above maximum ({FormatTick(gMax, options.DisplayCulture)})"));
            else if (value < gMin)
                AppendOffScaleMarker(sb, cx - midR - 4 - gOff, cy, -1, 0, gOff, Escape(c),
                    Escape($"Below minimum ({FormatTick(gMin, options.DisplayCulture)})"));

            // ── Center labels ────────────────────────────────────────────────────────────
            string label = FormatTick(value, options.DisplayCulture);
            sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(cy + 8)}\" text-anchor=\"middle\" " +
                $"font-size=\"22\" font-weight=\"bold\" fill=\"{Escape(options.Theme.TextColor)}\">{Escape(label)}</text>");

            if (!string.IsNullOrEmpty(series.Name))
                sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(cy + 28)}\" text-anchor=\"middle\" " +
                    $"class=\"axis-label\" fill=\"{Escape(options.Theme.TextColor)}\">{Escape(series.Name)}</text>");

            sb.AppendLine($"  <text x=\"{F(cx - midR - 6)}\" y=\"{F(cy + 14)}\" text-anchor=\"end\" " +
                $"class=\"axis-label\" fill=\"{Escape(options.Theme.TextColor)}\">{FormatTick(gMin, options.DisplayCulture)}</text>");
            sb.AppendLine($"  <text x=\"{F(cx + midR + 6)}\" y=\"{F(cy + 14)}\" text-anchor=\"start\" " +
                $"class=\"axis-label\" fill=\"{Escape(options.Theme.TextColor)}\">{FormatTick(gMax, options.DisplayCulture)}</text>");

            // ── Hover tooltip ────────────────────────────────────────────────────────────
            // Use a transparent rectangle covering the arc area as the hit target.
            // No .hit-area class to avoid the circle r-override CSS rule.
            if (options.RenderMode != SvgMode.Static)
            {
                double hitX = cx - radius;
                double hitY = cy - radius;
                BeginDataPoint(tooltipLayer, options, 0, value, series.Name, string.Empty, c, cx, cy - radius);
                tooltipLayer.AppendLine($"    <rect x=\"{F(hitX)}\" y=\"{F(hitY)}\" width=\"{F(radius * 2)}\" height=\"{F(radius)}\" fill=\"transparent\" stroke=\"none\"/>");
                // Violet highlight arc — same shape as value arc, slightly wider, fades in on hover
                if (frac > 0.001)
                    tooltipLayer.AppendLine($"    <path d=\"{trackPath}\" fill=\"none\" stroke=\"{ApplyAlpha(options.Theme.AccentColor, 0.55)}\"" +
                        $" stroke-width=\"{F(ringW + 5)}\" stroke-linecap=\"butt\"" +
                        $" pathLength=\"1\" stroke-dasharray=\"{Ratio(frac)} 2\" class=\"gauge-highlight\"/>");
                AppendTooltip(tooltipLayer, cx, cy - radius, series.Name, string.Empty, false, value, svgWidth, svgHeight, options, c);
                tooltipLayer.AppendLine($"  </g>");
            }
        }

        private static void AppendDataRingSeries(StringBuilder sb, Series series,
            ChartOptions options, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            StringBuilder tooltipLayer)
        {
            if (series.Data.Count == 0 || !series.Data[0].HasValue) return;

            double value  = series.Data[0]!.Value;
            var ringAxis  = series.YAxisIndex == 1 && options.YAxis2 != null ? options.YAxis2 : options.YAxis;
            double gMin   = ringAxis.Min ?? 0;
            double gMax   = ringAxis.Max ?? 100;
            if (Math.Abs(gMax - gMin) < double.Epsilon) gMax = gMin + 1;

            double frac = Math.Max(0, Math.Min(1, (value - gMin) / (gMax - gMin)));

            double cx = PaddingLeft + plotWidth  / 2.0;
            double cy = PaddingTop  + plotHeight / 2.0;

            // Ring geometry — wider hole than gauge to leave room for centre label
            double radius = Math.Min(plotWidth, plotHeight) / 2.0 * 0.8;
            double inner  = radius * 0.70;          // inner radius (= hole)
            double midR   = (radius + inner) / 2.0; // stroke centre radius
            double ringW  = radius - inner;          // stroke width
            double circ   = 2.0 * Math.PI * midR;   // actual circumference

            bool   animated = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string pdur     = Ratio(options.Animation.Duration.TotalSeconds) + "s";
            string pease    = SmilEasing(options.Animation.Easing);

            string c          = series.Color ?? options.Theme.Colors[0];
            string trackColor = options.Theme.GridLineColor;

            // ── Background track (full 360° ring) ──────────────────────────────────────────
            sb.AppendLine($"  <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(midR)}\" fill=\"none\"");
            sb.AppendLine($"          stroke=\"{Escape(trackColor)}\" stroke-width=\"{F(ringW)}\"/>");

            // ── Value arc ────────────────────────────────────────────────────────────────────
            // stroke-dasharray="C C", dashoffset=C*(1-frac): draws frac of the ring from 12 o’clock.
            // rotate(-90): shifts SVG circle start from 3 o’clock to 12 o’clock.
            if (frac > 0.001)
            {
                double targetOffset = circ * (1.0 - frac);
                if (animated)
                {
                    sb.AppendLine($"  <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(midR)}\" fill=\"none\"");
                    sb.AppendLine($"          stroke=\"{Escape(c)}\" stroke-width=\"{F(ringW)}\"");
                    sb.AppendLine($"          stroke-dasharray=\"{F(circ)} {F(circ)}\" stroke-dashoffset=\"{F(circ)}\"");
                    sb.AppendLine($"          transform=\"rotate(-90 {F(cx)} {F(cy)})\">");
                    sb.AppendLine($"    <animate attributeName=\"stroke-dashoffset\" from=\"{F(circ)}\" to=\"{F(targetOffset)}\"");
                    sb.AppendLine($"             dur=\"{pdur}\" fill=\"freeze\"{pease}/>");
                    sb.AppendLine($"  </circle>");
                }
                else
                {
                    sb.AppendLine($"  <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(midR)}\" fill=\"none\"");
                    sb.AppendLine($"          stroke=\"{Escape(c)}\" stroke-width=\"{F(ringW)}\"");
                    sb.AppendLine($"          stroke-dasharray=\"{F(circ)} {F(circ)}\" stroke-dashoffset=\"{F(targetOffset)}\"");
                    sb.AppendLine($"          transform=\"rotate(-90 {F(cx)} {F(cy)})\"/>");
                }
            }

            // ── Off-scale indicator ──────────────────────────────────────────────────────────
            // frac is clamped to [0,1]; mark above the ring (at 12 o'clock) when the true
            // value overflows the max (points clockwise) or underflows the min (points back).
            double rOff  = Math.Max(7.0, ringW * 0.55);
            double rTopY = cy - radius - 4;
            if (value > gMax)
                AppendOffScaleMarker(sb, cx + rOff, rTopY, 1, 0, rOff, Escape(c),
                    Escape($"Above maximum ({FormatTick(gMax, options.DisplayCulture)})"));
            else if (value < gMin)
                AppendOffScaleMarker(sb, cx - rOff, rTopY, -1, 0, rOff, Escape(c),
                    Escape($"Below minimum ({FormatTick(gMin, options.DisplayCulture)})"));

            // ── Centre label ───────────────────────────────────────────────────────────────
            var    dc           = series.DonutCenter;
            string valueText   = !string.IsNullOrEmpty(dc.CustomText) ? dc.CustomText
                                  : (Math.Abs(gMax - 100) < double.Epsilon && Math.Abs(gMin) < double.Epsilon)
                                    ? $"{FormatTick(value, options.DisplayCulture)}%"   // 0–100 scale → show %
                                    : FormatTick(value, options.DisplayCulture);
            string centreTitle = dc.CenterTitle ?? series.Name;
            string valueColor  = Escape(dc.TextColor      ?? options.Theme.TextColor);
            string titleColor  = Escape(dc.TitleTextColor ?? options.Theme.TextColor);

            int valueFontSize = dc.ValueFontSize  > 0 ? dc.ValueFontSize  : Math.Max(14, (int)(inner * 0.38));
            int titleFontSize = dc.CaptionFontSize > 0 ? dc.CaptionFontSize : Math.Max(10, (int)(inner * 0.20));

            // Clamp so the combined text block never overflows the ring hole.
            // Max safe font = 65 % of inner radius (accounts for character width + vertical offset).
            // Title is held to 32 % so both lines fit vertically inside 2*inner.
            valueFontSize = Math.Min(valueFontSize, Math.Max(8,  (int)(inner * 0.65)));
            titleFontSize = Math.Min(titleFontSize, Math.Max(6,  (int)(inner * 0.32)));

            if (!string.IsNullOrEmpty(centreTitle))
            {
                double gap      = 4.0;
                double titleCy  = cy - (gap + valueFontSize)  / 2.0;
                double valueCy  = cy + (gap + titleFontSize)  / 2.0;
                sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(titleCy)}\" text-anchor=\"middle\" dominant-baseline=\"central\"");
                sb.AppendLine($"        font-size=\"{titleFontSize}\" fill=\"{titleColor}\" opacity=\"0.65\">{Escape(centreTitle)}</text>");
                sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(valueCy)}\" text-anchor=\"middle\" dominant-baseline=\"central\"");
                sb.AppendLine($"        font-size=\"{valueFontSize}\" font-weight=\"bold\" fill=\"{valueColor}\">{Escape(valueText)}</text>");
            }
            else
            {
                sb.AppendLine($"  <text x=\"{F(cx)}\" y=\"{F(cy)}\" text-anchor=\"middle\" dominant-baseline=\"central\"");
                sb.AppendLine($"        font-size=\"{valueFontSize}\" font-weight=\"bold\" fill=\"{valueColor}\">{Escape(valueText)}</text>");
            }

            // ── Hover: transparent hit circle + violet glow arc ───────────────────────────────
            if (options.RenderMode != SvgMode.Static)
            {
                BeginDataPoint(tooltipLayer, options, 0, value, series.Name, string.Empty, c, cx, cy - radius - 10);
                tooltipLayer.AppendLine($"    <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(radius)}\" fill=\"transparent\" stroke=\"none\"/>");
                if (frac > 0.001)
                {
                    double targetOffset = circ * (1.0 - frac);
                    tooltipLayer.AppendLine($"    <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(midR)}\" fill=\"none\"");
                    tooltipLayer.AppendLine($"            stroke=\"{ApplyAlpha(options.Theme.AccentColor, 0.55)}\" stroke-width=\"{F(ringW + 5)}\"");
                    tooltipLayer.AppendLine($"            stroke-dasharray=\"{F(circ)} {F(circ)}\" stroke-dashoffset=\"{F(targetOffset)}\"");
                    tooltipLayer.AppendLine($"            transform=\"rotate(-90 {F(cx)} {F(cy)})\" class=\"gauge-highlight\"/>");
                }
                AppendTooltip(tooltipLayer, cx, cy - radius - 10, series.Name, string.Empty, false, value, svgWidth, svgHeight, options, c);
                tooltipLayer.AppendLine($"  </g>");
            }
        }

        /// <summary>Builds an SVG donut-arc path from <paramref name="fromDeg"/> to <paramref name="toDeg"/>.</summary>
        private static string ArcPath(double cx, double cy, double r, double ri,
            double fromDeg, double toDeg, bool largeArc)
        {
            int lg = largeArc ? 1 : 0;
            double sx  = cx + r  * Math.Cos(fromDeg * Math.PI / 180);
            double sy  = cy + r  * Math.Sin(fromDeg * Math.PI / 180);
            double ex  = cx + r  * Math.Cos(toDeg   * Math.PI / 180);
            double ey  = cy + r  * Math.Sin(toDeg   * Math.PI / 180);
            double six = cx + ri * Math.Cos(fromDeg * Math.PI / 180);
            double siy = cy + ri * Math.Sin(fromDeg * Math.PI / 180);
            double eix = cx + ri * Math.Cos(toDeg   * Math.PI / 180);
            double eiy = cy + ri * Math.Sin(toDeg   * Math.PI / 180);
            return $"M{F(sx)},{F(sy)} A{F(r)},{F(r)} 0 {lg},1 {F(ex)},{F(ey)} " +
                   $"L{F(eix)},{F(eiy)} A{F(ri)},{F(ri)} 0 {lg},0 {F(six)},{F(siy)} Z";
        }

        /// <summary>
        /// Draws a small triangle marking that a gauge/ring value lies outside the axis
        /// range (its arc is clamped to the limit). <paramref name="tipX"/>/<paramref name="tipY"/>
        /// is the pointed vertex and (<paramref name="dirX"/>, <paramref name="dirY"/>) the
        /// unit direction it points; the base is set back one <paramref name="size"/> behind it.
        /// </summary>
        private static void AppendOffScaleMarker(StringBuilder sb, double tipX, double tipY,
            double dirX, double dirY, double size, string fill, string title)
        {
            double px = -dirY, py = dirX;              // perpendicular (base) direction
            double bx = tipX - dirX * size;            // base centre
            double by = tipY - dirY * size;
            double half = size * 0.7;
            string d = $"M{F(tipX)},{F(tipY)} " +
                       $"L{F(bx + px * half)},{F(by + py * half)} " +
                       $"L{F(bx - px * half)},{F(by - py * half)} Z";
            sb.AppendLine($"  <path d=\"{d}\" fill=\"{fill}\"><title>{title}</title></path>");
        }

        // ------------------------------------------------------------------ Sprint 3 new series renderers (Sprint 2)

        /// <summary>
        /// Draws everything around horizontal bars: grid, value ticks, category labels, titles and
        /// reference lines. It is part of the axis pass, not of a series, so it is drawn once, sits
        /// behind every bar, and stays visible when a series is toggled off in the legend.
        /// </summary>
        private static void AppendBarAxes(StringBuilder sb, ChartOptions options, int svgHeight,
            int plotWidth, int plotHeight, int xAxisTitleY, CultureInfo? culture)
        {
            string textColor = Escape(options.Theme.TextColor);
            int plotRight = PaddingLeft + plotWidth, plotBottom = PaddingTop + plotHeight;

            // ---- Value axes: primary along the bottom, secondary (tick labels only) along the top
            for (int axisIndex = 0; axisIndex <= 1; axisIndex++)
            {
                if (!options.Series.Exists(s => s.Visible && s.Type == ChartType.Bar && AxisIndexOf(options, s) == axisIndex))
                    continue;
                bool primary = axisIndex == 0;
                var axis = primary ? options.YAxis : options.YAxis2!;
                bool log = IsLog(axis);
                var (min, max)   = ResolveAxisBounds(options, axisIndex);
                var (start, end) = ResolveAxisScale(options, axisIndex);
                double X(double v) => PaddingLeft + Frac(v, start, end, log) * plotWidth;

                if (axis.Visible)
                {
                    string gridColor = Escape(axis.GridLineColor ?? options.Theme.GridLineColor);
                    string gridOp    = options.Theme.ModernStyle ? " stroke-opacity=\"0.45\"" : string.Empty;
                    int    labelY    = primary ? plotBottom + 16 : PaddingTop - 6;
                    foreach (double tick in AxisTicks(axis, min, max))
                    {
                        double x = X(tick);
                        if (x < PaddingLeft - 1 || x > plotRight + 1) continue;
                        if (primary && axis.GridLineVisible)
                            sb.AppendLine($"  <line aria-hidden=\"true\" class=\"grid-line\" stroke=\"{gridColor}\"{gridOp} x1=\"{F(x)}\" y1=\"{PaddingTop}\" x2=\"{F(x)}\" y2=\"{plotBottom}\"/>");
                        sb.AppendLine($"  <text class=\"axis-label\" x=\"{F(x)}\" y=\"{labelY}\" text-anchor=\"middle\" fill=\"{textColor}\">{Escape(FormatAxisTick(tick, ValueTickFormat(options, axis), culture))}</text>");
                    }
                    int lineY = primary ? plotBottom : PaddingTop;
                    sb.AppendLine($"  <line class=\"axis-line\" x1=\"{PaddingLeft}\" y1=\"{lineY}\" x2=\"{plotRight}\" y2=\"{lineY}\"/>");

                    // When a bottom legend is present, xAxisTitleY places the title between the tick
                    // labels and the legend so the two never overlap.
                    if (!string.IsNullOrEmpty(axis.Title))
                    {
                        int titleY = !primary ? PaddingTop - 20 : xAxisTitleY >= 0 ? xAxisTitleY : svgHeight - CanvasPadding;
                        sb.AppendLine($"  <text class=\"axis-title\" x=\"{PaddingLeft + plotWidth / 2}\" y=\"{titleY}\" text-anchor=\"middle\" fill=\"{textColor}\">{Escape(axis.Title)}</text>");
                    }
                }

                // Plot bands and lines run vertically because the value axis is horizontal.
                foreach (var band in axis.PlotBands)
                {
                    double x1 = Math.Max(PaddingLeft, Math.Min(X(band.From), X(band.To)));
                    double x2 = Math.Min(plotRight,   Math.Max(X(band.From), X(band.To)));
                    if (x2 <= x1) continue;
                    sb.AppendLine($"  <rect x=\"{F(x1)}\" y=\"{PaddingTop}\" width=\"{F(x2 - x1)}\" height=\"{plotHeight}\" fill=\"{Escape(band.Color)}\"/>");
                    if (!string.IsNullOrEmpty(band.Label))
                        sb.AppendLine($"  <text class=\"axis-label\" x=\"{F(x2 - 4)}\" y=\"{PaddingTop + 12}\" text-anchor=\"end\" fill=\"{textColor}\">{Escape(band.Label)}</text>");
                }
                foreach (var pl in axis.PlotLines)
                {
                    double x = X(pl.Value);
                    if (x < PaddingLeft - 1 || x > plotRight + 1) continue;
                    sb.AppendLine($"  <line x1=\"{F(x)}\" y1=\"{PaddingTop}\" x2=\"{F(x)}\" y2=\"{plotBottom}\" stroke=\"{Escape(pl.Color)}\" stroke-width=\"{pl.Width}\"{BuildDashAttr(pl.DashStyle)}/>");
                    if (!string.IsNullOrEmpty(pl.Label))
                        sb.AppendLine($"  <text class=\"axis-label\" x=\"{F(x + 4)}\" y=\"{PaddingTop + 12}\" text-anchor=\"start\" fill=\"{Escape(pl.Color)}\">{Escape(pl.Label)}</text>");
                }
            }

            // ---- Category axis: down the left side
            if (!options.XAxis.Visible) return;
            sb.AppendLine($"  <line class=\"axis-line\" x1=\"{PaddingLeft}\" y1=\"{PaddingTop}\" x2=\"{PaddingLeft}\" y2=\"{plotBottom}\"/>");
            var cats = options.XAxis.Categories;
            for (int i = 0; i < cats?.Count; i++)
            {
                double y = PaddingTop + (i + 0.5) * plotHeight / cats.Count + 4;
                sb.AppendLine($"  <text class=\"axis-label\" x=\"{PaddingLeft - 8}\" y=\"{F(y)}\" text-anchor=\"end\" fill=\"{textColor}\">{Escape(cats[i])}</text>");
            }
            if (!string.IsNullOrEmpty(options.XAxis.Title))
                sb.AppendLine($"  <text class=\"axis-title\" transform=\"rotate(-90)\" x=\"{-(PaddingTop + plotHeight / 2)}\" y=\"{CanvasPadding}\" text-anchor=\"middle\" fill=\"{textColor}\">{Escape(options.XAxis.Title)}</text>");
        }

        private static void AppendBarSeries(StringBuilder sb, Series series, string color,
            ChartOptions options, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            double yMin, double yMax, string clipId, StringBuilder tooltipLayer,
            string? fillPaint = null)
        {
            int n = series.Data.Count;
            if (n == 0) return;

            string barFill = fillPaint ?? Escape(color);
            string barOp   = fillPaint != null ? Ratio(series.Fill?.Opacity ?? 1.0) : "0.85";

            // Count Bar series for side-by-side grouping
            int barCount = 0, barIdx = 0;
            foreach (var s in options.Series)
                if (s.Type == ChartType.Bar && s.Visible) { if (s == series) barIdx = barCount; barCount++; }

            bool hasCats  = options.XAxis.Categories?.Count > 0;
            int catCount  = hasCats ? options.XAxis.Categories!.Count : n;
            double groupH = (double)plotHeight / catCount;
            int barGroupCount = Math.Max(barCount, 1);
            double barH   = Math.Min(groupH * 0.8 / barGroupCount, MaxBarThickness);
            double barPad = (groupH - barH * barGroupCount) / 2.0;

            // Per-bar colours (ColorByPoint) apply when no custom fill overrides the colour.
            bool byPoint = fillPaint == null && series.ColorByPoint;

            // Modern sheen gradient (opt-in) — lighter at the free (right) end of each bar.
            if (fillPaint == null && !byPoint)
                barFill = ModernBarFill(sb, options, color, barFill, $"{clipId}-mbar-{barIdx}", horizontal: true);

            // Modern soft-shadow elevation (opt-in).
            string barShadow = options.Theme.ModernStyle ? $" filter=\"url(#{clipId}-shadow)\"" : string.Empty;

            bool log = IsLog(AxisOf(options, series));
            double baseFrac = BaselineFrac(yMin, yMax, log);
            double x0 = PaddingLeft + baseFrac * plotWidth;   // the line the bars grow from

            bool   bAnim  = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string bDur   = bAnim ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty;
            string bEase  = bAnim ? SmilEasing(options.Animation.Easing) : string.Empty;

            // Bars
            for (int i = 0; i < n; i++)
            {
                if (series.Data[i] is null) continue;
                double v    = series.Data[i]!.Value;
                double endX = PaddingLeft + BarFrac(v, yMin, yMax, log) * plotWidth;
                bool growsRight = endX == x0 ? yMax >= yMin : endX > x0;
                double barW = Math.Abs(endX - x0);
                double barX = Math.Min(x0, endX);
                double barY = PaddingTop + groupH * i + barPad + barH * barIdx;

                // ColorByPoint: each bar gets its own colour (with its own sheen gradient).
                string pointColor  = color;
                string thisBarFill = barFill;
                if (byPoint && PointColorFor(series, options, i) is string pc)
                {
                    pointColor  = pc;
                    thisBarFill = ModernBarFill(sb, options, pc, Escape(pc), $"{clipId}-mbar-{barIdx}-p{i}", horizontal: true);
                }

                sb.AppendLine($"  <g>");
                // Only the free end of the bar is rounded.
                AppendBarShape(sb, "    ", clipId, barX, barY, barW, barH,
                    growsRight ? BarEnd.Right : BarEnd.Left,
                    thisBarFill, barOp, barShadow, series, options,
                    bAnim, x0, barY, 0, barH, bDur, bEase);
                sb.AppendLine($"  </g>");

                if (series.DataLabel.Enabled)
                {
                    // Label the visible end: a bar longer than the axis is cut off at the plot edge.
                    double visibleEnd = Math.Max(PaddingLeft, Math.Min(endX, PaddingLeft + plotWidth));
                    AppendBarEndDataLabel(sb, visibleEnd, growsRight, Math.Abs(visibleEnd - x0),
                        barY + barH / 2 + series.DataLabel.VerticalOffset.GetValueOrDefault(),
                        FormatDataLabel(v, series.DataLabel.FormatString, options.DisplayCulture),
                        series.DataLabel.TextColor ?? options.Theme.TextColor, series.DataLabel.BackgroundColor, series.DataLabel.TextFontSize);
                }

                if (options.RenderMode != SvgMode.Static)
                {
                    BeginDataPoint(tooltipLayer, options, i, v, series.Name, CategoryLabel(options, i), pointColor, barX + barW / 2, barY + barH / 2);
                    AppendHoverBandH(tooltipLayer, options, PaddingTop + groupH * i + groupH / 2.0, groupH, plotWidth);
                    tooltipLayer.AppendLine($"    <rect x=\"{F(barX)}\" y=\"{F(barY)}\" width=\"{F(barW)}\" height=\"{F(barH)}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, barX + barW / 2, barY + barH / 2, series.Name, CategoryLabel(options, i), false, v, svgWidth, svgHeight, options, pointColor);
                    tooltipLayer.AppendLine($"  </g>");
                }
            }
        }

    }
}
