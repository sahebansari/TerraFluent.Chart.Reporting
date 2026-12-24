using System;
using System.Collections.Generic;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;

namespace TerraFluent.Chart.Reporting.Builder
{
    // Overloads for points with their own X position.
    public sealed partial class ChartSeriesBuilder
    {
        /// <summary>
        /// Adds a <see cref="ChartType.Line"/> series whose points are spaced by their X value. Points are
        /// joined in the order given. Dates turn the X axis into a time axis.
        /// </summary>
        public ChartSeriesBuilder AddLine(string name, IEnumerable<XYPoint> points, Action<SeriesBuilder>? configure = null)
            => AddPoints(name, ChartType.Line, points, configure);

        /// <summary>
        /// Adds a <see cref="ChartType.Spline"/> (smooth curve) series whose points are spaced by their X
        /// value. Dates turn the X axis into a time axis.
        /// </summary>
        public ChartSeriesBuilder AddSpline(string name, IEnumerable<XYPoint> points, Action<SeriesBuilder>? configure = null)
            => AddPoints(name, ChartType.Spline, points, configure);

        /// <summary>
        /// Adds an <see cref="ChartType.Area"/> series whose points are spaced by their X value. Dates turn
        /// the X axis into a time axis.
        /// </summary>
        public ChartSeriesBuilder AddArea(string name, IEnumerable<XYPoint> points, Action<SeriesBuilder>? configure = null)
            => AddPoints(name, ChartType.Area, points, configure);

        /// <summary>
        /// Adds a <see cref="ChartType.Column"/> series whose columns stand at their X value. They are as
        /// wide as the smallest distance between two of them allows. Dates turn the X axis into a time axis.
        /// </summary>
        public ChartSeriesBuilder AddColumn(string name, IEnumerable<XYPoint> points, Action<SeriesBuilder>? configure = null)
            => AddPoints(name, ChartType.Column, points, configure);

        /// <summary>
        /// Adds a <see cref="ChartType.Scatter"/> series whose dots sit at their X value. Dates turn the
        /// X axis into a time axis.
        /// </summary>
        public ChartSeriesBuilder AddScatter(string name, IEnumerable<XYPoint> points, Action<SeriesBuilder>? configure = null)
            => AddPoints(name, ChartType.Scatter, points, configure);

        private ChartSeriesBuilder AddPoints(string name, ChartType type, IEnumerable<XYPoint> points, Action<SeriesBuilder>? configure)
        {
            if (name is null) throw new ArgumentNullException(nameof(name));
            if (points is null) throw new ArgumentNullException(nameof(points));

            var series = new Series { Name = name, Type = type };
            foreach (var p in points)
            {
                series.XValues.Add(p.X);
                series.Data.Add(p.Y);
            }
            configure?.Invoke(new SeriesBuilder(series));
            _series.Add(series);
            return this;
        }
    }
}
