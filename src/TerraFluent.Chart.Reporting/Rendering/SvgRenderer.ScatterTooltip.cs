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
        private static void AppendScatterSeries(StringBuilder sb, Series series, string color,
            ChartOptions options, XScale xScale, int svgWidth, int svgHeight, int plotWidth, int plotHeight,
            double yMin, double yMax, string clipId, StringBuilder tooltipLayer)
        {
            var at = xScale.Points(series, series.Data.Count);
            bool yLog = IsLog(AxisOf(options, series));

            bool   sAnim = options.Animation.Enabled && options.RenderMode != SvgMode.Static;
            string sDur  = sAnim ? Ratio(options.Animation.Duration.TotalSeconds) + "s" : string.Empty;
            string sEase = sAnim ? SmilEasing(options.Animation.Easing) : string.Empty;
            // Resolved scatter marker border — falls back to the chart background so dots get a
            // "knockout" halo separating them from the series fill on any theme colour.
            string scStroke  = !string.IsNullOrEmpty(series.BorderColor) ? Escape(series.BorderColor!) : Escape(options.ResolvedBackgroundColor);
            string scStrokeW = series.BorderWidth > 0 ? series.BorderWidth.ToString(CultureInfo.InvariantCulture) : "1.5";

            for (int i = 0; i < series.Data.Count; i++)
            {
                if (series.Data[i] is null || !at.Has(i)) continue;
                double v  = series.Data[i]!.Value;
                double px = at.Center(i);
                double py = PaddingTop + plotHeight - Frac(v, yMin, yMax, yLog) * plotHeight;

                string clip = DotClip(px, py, plotWidth, plotHeight, clipId);

                // Scatter dot shape in sb
                int scR = series.MarkerSize ?? 5;
                string scRs = scR.ToString(CultureInfo.InvariantCulture);
                if (series.MarkerSymbol == Enums.MarkerSymbol.Circle)
                {
                    if (sAnim)
                    {
                        sb.AppendLine($"  <circle{clip} cx=\"{F(px)}\" cy=\"{F(py)}\" r=\"0\" fill=\"{Escape(color)}\" stroke=\"{scStroke}\" stroke-width=\"{scStrokeW}\">");
                        sb.AppendLine($"    <animate attributeName=\"r\" from=\"0\" to=\"{scRs}\" dur=\"{sDur}\" fill=\"freeze\"{sEase}/>");
                        sb.AppendLine($"  </circle>");
                    }
                    else
                    {
                        sb.AppendLine($"  <circle{clip} cx=\"{F(px)}\" cy=\"{F(py)}\" r=\"{scRs}\" fill=\"{Escape(color)}\" stroke=\"{scStroke}\" stroke-width=\"{scStrokeW}\"/>");
                    }
                }
                else
                {
                    // Non-circular symbols fade in (SMIL opacity) rather than growing a radius.
                    double scStrokeWv = series.BorderWidth > 0 ? series.BorderWidth : 1.5;
                    if (sAnim)
                    {
                        string shape = MarkerShape(series.MarkerSymbol, px, py, scR, Escape(color), scStroke, scStrokeWv, clip + " opacity=\"0\"");
                        // Insert the animate child before the self-closing slash.
                        shape = shape.Substring(0, shape.Length - 2) + ">";
                        sb.AppendLine("  " + shape);
                        sb.AppendLine($"    <animate attributeName=\"opacity\" from=\"0\" to=\"1\" dur=\"{sDur}\" fill=\"freeze\"{sEase}/>");
                        string closeTag = series.MarkerSymbol == Enums.MarkerSymbol.Square ? "rect" : "polygon";
                        sb.AppendLine($"  </{closeTag}>");
                    }
                    else
                    {
                        AppendMarkerShape(sb.Append("  "), series.MarkerSymbol, px, py, scR, Escape(color), scStroke, scStrokeWv, clip).AppendLine();
                    }
                }
                // Tooltip in overlay layer
                if (options.RenderMode != SvgMode.Static)
                {
                    BeginDataPoint(tooltipLayer, options, i, v, series.Name, at.Label(i), color, px, py - 14, extraAttr: at.Attribute(i));
                    AppendHoverBandV(tooltipLayer, options, px, at.Width, plotHeight);
                    tooltipLayer.AppendLine($"    <circle cx=\"{F(px)}\" cy=\"{F(py)}\" r=\"{F(HitRadius(scR))}\" class=\"hit-area\" stroke=\"none\"/>");
                    AppendTooltip(tooltipLayer, px, py - 14, series.Name, at.Label(i), at.IsContinuous, v, svgWidth, svgHeight, options,
                        color, PaddingTop, PaddingTop + plotHeight);
                    tooltipLayer.AppendLine($"  </g>");
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Clip attribute of a dot or bubble centred at the given pixel. One on the edge of the plot is
        /// drawn whole and gets none; one beyond an explicit axis end is cut off.
        /// </summary>
        private static string DotClip(double px, double py, int plotWidth, int plotHeight, string clipId)
        {
            bool inside = px >= PaddingLeft - 0.5 && px <= PaddingLeft + plotWidth + 0.5
                       && py >= PaddingTop - 0.5 && py <= PaddingTop + plotHeight + 0.5;
            return inside ? string.Empty : $" clip-path=\"url(#{clipId})\"";
        }

        /// <summary>
        /// Radius of the area in which a dot or bubble reacts to the mouse: its own size, but large
        /// enough to hit when the mark is small.
        /// </summary>
        private static double HitRadius(double markRadius) => Math.Max(8, markRadius);

        /// <summary>
        /// Opens the hover group of one data point; the caller closes it. The embedded script reads
        /// clicks, shared and synchronised tooltips, drill-down and screen-reader labels from these
        /// attributes, so a chart type gets all of them by opening its groups here.
        /// </summary>
        /// <param name="layer">The overlay drawn above all series.</param>
        /// <param name="options">The chart.</param>
        /// <param name="index">Position of the point in the series' data.</param>
        /// <param name="value">The value as supplied, not a stack total or a share.</param>
        /// <param name="seriesName">Name of the series.</param>
        /// <param name="category">What the point stands for on the category axis.</param>
        /// <param name="color">Colour of the mark.</param>
        /// <param name="x">Tooltip anchor.</param>
        /// <param name="y">Tooltip anchor.</param>
        /// <param name="valueText">Display text; defaults to the value as the tooltip formats it.</param>
        /// <param name="extraAttr">Further attributes, already escaped and starting with a space.</param>
        private static void BeginDataPoint(StringBuilder layer, ChartOptions options, int index, double value,
            string seriesName, string category, string color, double x, double y,
            string? valueText = null, string extraAttr = "")
        {
            layer.Append("  <g class=\"data-point\"").Append(extraAttr)
                 .Append(" data-di=\"").Append(index.ToString(CultureInfo.InvariantCulture))
                 .Append("\" data-raw=\"").Append(value.ToString("R", CultureInfo.InvariantCulture))
                 .Append("\" data-val=\"").Append(Escape(valueText ?? TooltipValue(value, options)))
                 .Append("\" data-name=\"").Append(Escape(seriesName))
                 .Append("\" data-color=\"").Append(Escape(color))
                 .Append("\" data-ax=\"");
            AppendF(layer, x).Append("\" data-ay=\"");
            AppendF(layer, y).Append("\" data-xlabel=\"").Append(Escape(category)).AppendLine("\">");
        }

        /// <summary>The category of point <paramref name="i"/>, or its index on an axis without categories.</summary>
        private static string CategoryLabel(ChartOptions options, int i)
            => options.XAxis.Categories?.Count > i ? options.XAxis.Categories[i] : i.ToString(CultureInfo.InvariantCulture);

        /// <summary>A value as tooltips show it: decimals, prefix, suffix and culture applied.</summary>
        private static string TooltipValue(double value, ChartOptions options)
        {
            var t = options.Tooltip;
            string number = t.ValueDecimals.HasValue
                ? value.ToString("F" + t.ValueDecimals.Value.ToString(CultureInfo.InvariantCulture),
                    options.DisplayCulture ?? CultureInfo.InvariantCulture)
                : FormatTick(value, options.DisplayCulture);
            return t.ValuePrefix + number + t.ValueSuffix;
        }

        /// <summary>Both ends of a range as tooltips show them, e.g. <c>10–60</c>.</summary>
        private static string TooltipRange(double from, double to, ChartOptions options)
            => TooltipValue(from, options) + "\u2013" + TooltipValue(to, options);

        private static void AppendDataPoint(StringBuilder sb, StringBuilder tooltipLayer,
            double cx, double cy,
            string color, string seriesName, double value, int svgWidth, int svgHeight,
            ChartOptions options,
            bool markerEnabled = true, int markerSize = 4,
            string markerBorderColor = ChartColor.White,
            double crosshairTop = -1, double crosshairBottom = -1,
            int dataIndex = -1, string xLabel = "",
            Enums.MarkerSymbol markerSymbol = Enums.MarkerSymbol.Circle,
            bool suppressVisibleMarker = false, string? rsGroupId = null,
            bool hollowMarker = false,
            double bandWidth = 0, string? bandFill = null, double? rawValue = null, string xAttr = "")
        {
            if (!markerEnabled && !suppressVisibleMarker) return;
            string rHit = F(HitRadius(markerSize));
            // Shape in sb
            if (!suppressVisibleMarker)
            {
                // Modern hollow ring: background-filled dot outlined in the series colour.
                if (hollowMarker)
                    AppendMarkerShape(sb.Append("  "), markerSymbol, cx, cy, markerSize, Escape(markerBorderColor), Escape(color), 2.0).AppendLine();
                else
                    AppendMarkerShape(sb.Append("  "), markerSymbol, cx, cy, markerSize, Escape(color), Escape(markerBorderColor), 1.5).AppendLine();
            }
            // Tooltip hit-area in overlay layer
            if (options.RenderMode != SvgMode.Static)
            {
                string rsAttr = rsGroupId != null ? $" data-rspid=\"{Escape(rsGroupId)}\"" : "";
                BeginDataPoint(tooltipLayer, options, dataIndex, rawValue ?? value, seriesName, xLabel, color, cx, cy - 20,
                    TooltipValue(value, options), rsAttr + xAttr);
                // Modern hover highlight band — full-height strip behind the hovered point.
                if (bandFill != null && bandWidth > 0 && crosshairTop >= 0 && crosshairBottom > crosshairTop)
                    tooltipLayer.AppendLine($"    <rect class=\"hover-band\" x=\"{F(cx - bandWidth / 2)}\" y=\"{F(crosshairTop)}\" width=\"{F(bandWidth)}\" height=\"{F(crosshairBottom - crosshairTop)}\" rx=\"6\" fill=\"{bandFill}\"/>");
                tooltipLayer.AppendLine($"    <circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{rHit}\" class=\"hit-area\" stroke=\"none\"/>");
                AppendTooltip(tooltipLayer, cx, cy - 20, seriesName, xLabel, xAttr.Length > 0, value, svgWidth, svgHeight, options,
                    color, crosshairTop, crosshairBottom);
                tooltipLayer.AppendLine($"  </g>");
            }
        }

        /// <summary>
        /// Builds the SVG element for a data-point marker of the given <paramref name="symbol"/>,
        /// centred at (<paramref name="cx"/>, <paramref name="cy"/>) with half-extent
        /// <paramref name="size"/>. Circle → <c>&lt;circle&gt;</c>; all others → <c>&lt;polygon&gt;</c>.
        /// </summary>
        private static string MarkerShape(Enums.MarkerSymbol symbol, double cx, double cy, double size,
            string fill, string stroke, double strokeW, string extraAttr = "")
            => AppendMarkerShape(new StringBuilder(160), symbol, cx, cy, size, fill, stroke, strokeW, extraAttr).ToString();

        /// <summary>
        /// Appends the marker element produced by <see cref="MarkerShape"/> directly to
        /// <paramref name="sb"/> (no intermediate strings — markers are emitted once per point).
        /// </summary>
        private static StringBuilder AppendMarkerShape(StringBuilder sb, Enums.MarkerSymbol symbol,
            double cx, double cy, double size, string fill, string stroke, double strokeW, string extraAttr = "")
        {
            switch (symbol)
            {
                case Enums.MarkerSymbol.Square:
                    AppendF(sb.Append("<rect x=\""), cx - size);
                    AppendF(sb.Append("\" y=\""), cy - size);
                    AppendF(sb.Append("\" width=\""), size * 2);
                    AppendF(sb.Append("\" height=\""), size * 2);
                    sb.Append("\" ");
                    break;
                case Enums.MarkerSymbol.Diamond:
                    AppendXY(sb.Append("<polygon points=\""), cx, cy - size);
                    AppendXY(sb.Append(' '), cx + size, cy);
                    AppendXY(sb.Append(' '), cx, cy + size);
                    AppendXY(sb.Append(' '), cx - size, cy);
                    sb.Append("\" ");
                    break;
                case Enums.MarkerSymbol.Triangle:
                    AppendXY(sb.Append("<polygon points=\""), cx, cy - size);
                    AppendXY(sb.Append(' '), cx + size, cy + size);
                    AppendXY(sb.Append(' '), cx - size, cy + size);
                    sb.Append("\" ");
                    break;
                case Enums.MarkerSymbol.TriangleDown:
                    AppendXY(sb.Append("<polygon points=\""), cx, cy + size);
                    AppendXY(sb.Append(' '), cx + size, cy - size);
                    AppendXY(sb.Append(' '), cx - size, cy - size);
                    sb.Append("\" ");
                    break;
                case Enums.MarkerSymbol.Circle:
                default:
                    AppendF(sb.Append("<circle cx=\""), cx);
                    AppendF(sb.Append("\" cy=\""), cy);
                    AppendF(sb.Append("\" r=\""), size);
                    sb.Append("\" ");
                    break;
            }
            sb.Append("fill=\"").Append(fill).Append("\" stroke=\"").Append(stroke).Append("\" stroke-width=\"");
            AppendF(sb, strokeW).Append('"').Append(extraAttr).Append("/>");
            return sb;
        }

        // ------------------------------------------------------------------ zones / thresholds

        /// <summary>
        /// Returns the zone colour for <paramref name="value"/>, or <paramref name="fallback"/> when
        /// no zone matches. Zones are matched in ascending bound order; a null bound matches anything.
        /// </summary>
        private static string ZoneColorFor(List<Models.SeriesZone> zones, double value, string fallback)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                if (z.Value == null || value <= z.Value.Value)
                    return z.Color;
            }
            return fallback;
        }

        /// <summary>
        /// Splits a contiguous line segment into colour runs at zone-threshold crossings, inserting
        /// interpolated crossing points so each run is drawn in a single zone colour.
        /// </summary>
        private static List<(List<(double x, double y)> pts, string color)> BuildZonedRuns(
            List<(double x, double y, double value)> seg, List<Models.SeriesZone> zones, string fallback)
        {
            // Finite zone bounds act as crossing thresholds.
            var bounds = new List<double>();
            foreach (var z in zones) if (z.Value.HasValue) bounds.Add(z.Value.Value);
            bounds.Sort();

            // Augment the segment with interpolated crossing points.
            var aug = new List<(double x, double y, double value)> { seg[0] };
            for (int i = 1; i < seg.Count; i++)
            {
                var a = seg[i - 1];
                var b = seg[i];
                double lo = Math.Min(a.value, b.value), hi = Math.Max(a.value, b.value);
                var cross = new List<double>();
                foreach (var t in bounds) if (t > lo && t < hi) cross.Add(t);
                cross.Sort((p, q) => a.value <= b.value ? p.CompareTo(q) : q.CompareTo(p));
                foreach (var t in cross)
                {
                    double frac = (t - a.value) / (b.value - a.value);
                    aug.Add((a.x + (b.x - a.x) * frac, a.y + (b.y - a.y) * frac, t));
                }
                aug.Add(b);
            }

            var runs = new List<(List<(double x, double y)> pts, string color)>();
            if (aug.Count < 2) return runs;

            string ColorForEdge(int j) => ZoneColorFor(zones, (aug[j].value + aug[j + 1].value) / 2.0, fallback);

            var curPts = new List<(double x, double y)> { (aug[0].x, aug[0].y), (aug[1].x, aug[1].y) };
            string curColor = ColorForEdge(0);
            for (int k = 2; k < aug.Count; k++)
            {
                string c = ColorForEdge(k - 1);
                if (c == curColor)
                {
                    curPts.Add((aug[k].x, aug[k].y));
                }
                else
                {
                    runs.Add((curPts, curColor));
                    curPts = new List<(double x, double y)> { (aug[k - 1].x, aug[k - 1].y), (aug[k].x, aug[k].y) };
                    curColor = c;
                }
            }
            runs.Add((curPts, curColor));
            return runs;
        }

        /// <summary>Draws the tooltip of one data point into its hover group.</summary>
        /// <param name="sb">The overlay drawn above all series.</param>
        /// <param name="x">Tooltip anchor.</param>
        /// <param name="y">Tooltip anchor.</param>
        /// <param name="label">Name of the series, or of the slice.</param>
        /// <param name="category">What the point stands for on the X axis; the <c>{x}</c> token.</param>
        /// <param name="hasXValue">
        /// True on a numeric or time axis. A point there may lie between two labels, so the tooltip
        /// states its X value unless the caller chose a format.
        /// </param>
        /// <param name="value">The value.</param>
        /// <param name="svgWidth">Width of the chart.</param>
        /// <param name="svgHeight">Height of the chart.</param>
        /// <param name="options">The chart.</param>
        /// <param name="seriesColor">Colour of the bullet; none when empty.</param>
        /// <param name="crosshairTop">Top of the guide line; none when negative.</param>
        /// <param name="crosshairBottom">Bottom of the guide line; none when negative.</param>
        /// <param name="valueText">Display text; defaults to the value as the tooltip formats it.</param>
        private static void AppendTooltip(StringBuilder sb, double x, double y, string label,
            string category, bool hasXValue, double value,
            int svgWidth, int svgHeight, ChartOptions options,
            string seriesColor = "",
            double crosshairTop = -1, double crosshairBottom = -1, string? valueText = null)
        {
            var tooltip = options.Tooltip;
            if (!tooltip.Enabled) return;

            string fullValue = valueText ?? TooltipValue(value, options);

            // ── Build display lines ───────────────────────────────────────────────────────
            string? headerTemplate = tooltip.HeaderFormat;
            if (string.IsNullOrEmpty(headerTemplate) && hasXValue && tooltip.Format == null && tooltip.PointFormat == null)
                headerTemplate = "{x}";
            bool isMultiLine = !string.IsNullOrEmpty(headerTemplate);
            string headerText = isMultiLine ? Fill(headerTemplate!) : string.Empty;
            string pointText = Fill((isMultiLine ? tooltip.PointFormat : null) ?? tooltip.Format ?? "{label}: {value}");

            string Fill(string template) => template
                .Replace("{label}", label)
                .Replace("{series}", label)
                .Replace("{x}", category)
                .Replace("{value}", fullValue);

            // ── Layout constants ─────────────────────────────────────────────────────────
            bool hasBullet  = !string.IsNullOrEmpty(seriesColor);
            double pad      = tooltip.Padding;
            const double BulletSize = 8.0;
            const double BulletGap  = 6.0;
            const double LineH      = 16.0;
            const double NotchH     = 7.0;
            const double NotchW     = 12.0;
            double boxH = isMultiLine ? 44.0 : 28.0;

            // Box width: driven by the longer of header / point line plus bullet indent
            string longestLine = isMultiLine && TextLength(headerText) > TextLength(pointText)
                ? headerText : pointText;
            double bulletIndent = hasBullet ? BulletSize + BulletGap : 0.0;
            double boxW = Math.Max(TextLength(longestLine) * 7.2 + bulletIndent + pad * 2, 80.0);

            // ── Position ────────────────────────────────────────────────────────────────
            double boxX = Math.Max(2.0, Math.Min(x - boxW / 2.0, svgWidth - boxW - 2.0));
            double boxY = Math.Max(2.0, y - boxH - (tooltip.ShowArrow ? NotchH : 0.0));
            if (boxY + boxH + NotchH > svgHeight - 2.0)
                boxY = svgHeight - boxH - NotchH - 2.0;

            // Notch tip: near anchor x, clamped inside the box
            double ntx = Math.Max(boxX + NotchW, Math.Min(x, boxX + boxW - NotchW));
            double nty = boxY + boxH;

            // ── Crosshair vertical guide line (behind the tooltip box) ───────────────────
            if (tooltip.Crosshair && crosshairTop >= 0 && crosshairBottom >= 0)
            {
                sb.AppendLine($"    <line class=\"crosshair-x\"" +
                    $" x1=\"{F(x)}\" y1=\"{F(crosshairTop)}\" x2=\"{F(x)}\" y2=\"{F(crosshairBottom)}\"" +
                    $" stroke=\"{Escape(tooltip.CrosshairColor)}\" stroke-width=\"{tooltip.CrosshairWidth}\"" +
                    $" pointer-events=\"none\"/>");
            }

            // ── Border attribute ─────────────────────────────────────────────────────────
            string borderAttr = tooltip.BorderWidth > 0 && !string.IsNullOrEmpty(tooltip.BorderColor)
                ? $" stroke=\"{Escape(tooltip.BorderColor!)}\" stroke-width=\"{tooltip.BorderWidth}\""
                : string.Empty;

            // ── Box ──────────────────────────────────────────────────────────────────────
            sb.AppendLine($"    <rect class=\"tooltip-bg\" x=\"{F(boxX)}\" y=\"{F(boxY)}\" width=\"{F(boxW)}\" height=\"{F(boxH)}\" rx=\"{tooltip.BorderRadius}\"{borderAttr}/>");

            // ── Arrow / notch ────────────────────────────────────────────────────────────
            if (tooltip.ShowArrow)
                sb.AppendLine($"    <polygon class=\"tooltip-bg\" points=\"{F(ntx - NotchW / 2)},{F(nty)} {F(ntx + NotchW / 2)},{F(nty)} {F(ntx)},{F(nty + NotchH)}\"/>");

            // ── Color bullet (series swatch) ────────────────────────────
            if (hasBullet)
            {
                // Bullet sits on the point text line (single) or second line (multi)
                double bulletCY = isMultiLine
                    ? boxY + LineH + 11.0                   // vertically centred on the point row
                    : boxY + boxH / 2.0;
                double bulletTY = bulletCY - BulletSize / 2.0;
                sb.AppendLine($"    <rect class=\"tooltip-bullet\" x=\"{F(boxX + pad)}\" y=\"{F(bulletTY)}\" width=\"{BulletSize.ToString("F0", CultureInfo.InvariantCulture)}\" height=\"{BulletSize.ToString("F0", CultureInfo.InvariantCulture)}\" rx=\"2\" fill=\"{Escape(seriesColor)}\"/>");
            }

            // ── Text lines ───────────────────────────────────────────────────────────────
            double textStartX = hasBullet ? boxX + pad + BulletSize + BulletGap : boxX + boxW / 2.0;
            string textAnchor = hasBullet ? "start" : "middle";

            if (isMultiLine)
            {
                // Header line: bold, no bullet indent (spans full box)
                double headerX = hasBullet ? boxX + pad : boxX + boxW / 2.0;
                sb.AppendLine($"    <text class=\"tooltip-text\" x=\"{F(headerX)}\" y=\"{F(boxY + 15.0)}\" text-anchor=\"{textAnchor}\" style=\"font-weight:bold\">{Escape(headerText)}</text>");
                // Point line: indented when bullet is shown
                sb.AppendLine($"    <text class=\"tooltip-text\" x=\"{F(textStartX)}\" y=\"{F(boxY + 15.0 + LineH)}\" text-anchor=\"{textAnchor}\">{Escape(pointText)}</text>");
            }
            else
            {
                sb.AppendLine($"    <text class=\"tooltip-text\" x=\"{F(textStartX)}\" y=\"{F(boxY + 18.0)}\" text-anchor=\"{textAnchor}\">{Escape(pointText)}</text>");
            }
        }

        // ================================================================== New chart-type renderers

        // ------------------------------------------------------------------ Bubble

    }
}
