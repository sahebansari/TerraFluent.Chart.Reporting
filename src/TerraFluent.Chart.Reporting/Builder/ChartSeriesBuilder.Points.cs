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
            bool dates = false, numbers = false;
            foreach (var p in points)
            {
                series.XValues.Add(p.X);
                series.Data.Add(p.Y);
                if (p.IsDate) dates = true; else numbers = true;
            }
            PrepareXAxis(name, dates, numbers);
            configure?.Invoke(new SeriesBuilder(series));
            _series.Add(series);
            return this;
        }

        internal List<Series> AllSeries => _series;

        /// <summary>
        /// Turns the X axis into a time axis for a series with dates. Numbers and dates on one axis would
        /// put them tens of thousands of days apart, so that is refused, unless the chart asked for a time
        /// axis itself and so knows that its numbers count days.
        /// </summary>
        internal void PrepareXAxis(string seriesName, bool dates, bool numbers)
        {
            bool isTime = _xAxis.Type == AxisType.Time;
            if (isTime && !_xAxis.IsTimeBecauseOfDates) return;

            bool othersHaveX = _series.Exists(s => s.XValues.Count > 0 || s.BubbleData.Count > 0);
            if ((dates && numbers) || (othersHaveX && (isTime ? numbers : dates)))
                throw new ArgumentException($"Series '{seriesName}' puts numbers and dates on the same X axis. Use one of them for all points.");

            if (numbers && isTime) _xAxis.Type = AxisType.Linear;   // the series with dates were removed
            if (!dates || isTime) return;
            if (_xAxis.Type == AxisType.DateTime) _xAxis.DateTimeLabelFormat = null;   // chosen for other labels
            _xAxis.Type = AxisType.Time;
            _xAxis.IsTimeBecauseOfDates = true;
        }
    }
}
