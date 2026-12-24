using System;
using System.Collections.Generic;
using TerraFluent.Chart.Reporting.Enums;
using TerraFluent.Chart.Reporting.Models;

namespace TerraFluent.Chart.Reporting.Builder
{
    /// <summary>
    /// Adds series whose values are read from a list of objects. Obtained from
    /// <see cref="ChartBuilder.Bind{T}"/>.
    /// </summary>
    /// <typeparam name="T">Type of the objects, one per data point.</typeparam>
    public sealed class BoundSeriesBuilder<T>
    {
        private readonly List<T> _items;
        private readonly Axis _xAxis;
        private readonly ChartSeriesBuilder _series;

        internal BoundSeriesBuilder(List<T> items, Axis xAxis, ChartSeriesBuilder series)
        {
            _items  = items;
            _xAxis  = xAxis;
            _series = series;
        }

        /// <summary>
        /// Reads the X-axis labels (slice names for a pie) from the objects, replacing any set earlier.
        /// A <c>null</c> label is left blank.
        /// </summary>
        public BoundSeriesBuilder<T> Category(Func<T, string?> label)
        {
            if (label is null) throw new ArgumentNullException(nameof(label));
            var labels = _items.ConvertAll(item => label(item) ?? string.Empty);
            _xAxis.Categories.Clear();
            _xAxis.Categories.AddRange(labels);
            return this;
        }

        /// <summary>
        /// Reads the date of each data point from the objects and turns the X axis into a time axis, so
        /// that points are spaced by the time between them. Applies to every series added here.
        /// </summary>
        public BoundSeriesBuilder<T> X(Func<T, DateTime> date)
        {
            if (date is null) throw new ArgumentNullException(nameof(date));
            return this;
        }

        /// <summary>
        /// Reads the X position of each data point from the objects, so that points are spaced by it.
        /// Applies to every series added here.
        /// </summary>
        public BoundSeriesBuilder<T> X<TValue>(Func<T, TValue> position) where TValue : struct, IConvertible
        {
            if (position is null) throw new ArgumentNullException(nameof(position));
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Line"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddLine<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddLine(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Line"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddLine<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddLine(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Spline"/> (smooth curve) series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddSpline<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddSpline(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Spline"/> (smooth curve) series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddSpline<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddSpline(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds an <see cref="ChartType.Area"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddArea<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddArea(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds an <see cref="ChartType.Area"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddArea<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddArea(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Column"/> (vertical bar) series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddColumn<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddColumn(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Column"/> (vertical bar) series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddColumn<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddColumn(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Bar"/> (horizontal) series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddBar<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddBar(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Bar"/> (horizontal) series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddBar<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddBar(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Scatter"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddScatter<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddScatter(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Scatter"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddScatter<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddScatter(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Pie"/> (or donut) series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddPie<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddPie(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Pie"/> (or donut) series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddPie<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddPie(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Radar"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddRadar<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddRadar(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Radar"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddRadar<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddRadar(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Funnel"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddFunnel<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddFunnel(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Funnel"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddFunnel<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddFunnel(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Treemap"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddTreemap<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddTreemap(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Treemap"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddTreemap<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddTreemap(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Stream"/> series; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> AddStream<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddStream(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a <see cref="ChartType.Stream"/> series; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> AddStream<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.AddStream(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a series of the chart's primary type; <paramref name="value"/> reads its numbers from the objects.</summary>
        public BoundSeriesBuilder<T> Add<TValue>(string name, Func<T, TValue> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.Add(name, Read(value), configure);
            return this;
        }

        /// <summary>Adds a series of the chart's primary type; <paramref name="value"/> reads its numbers from the objects, with <c>null</c> for missing values.</summary>
        public BoundSeriesBuilder<T> Add<TValue>(string name, Func<T, TValue?> value, Action<SeriesBuilder>? configure = null)
            where TValue : struct, IConvertible
        {
            _series.Add(name, Read(value), configure);
            return this;
        }

        /// <summary>
        /// Adds a <see cref="ChartType.Waterfall"/> series; <paramref name="value"/> reads its steps from
        /// the objects. <paramref name="isTotal"/> marks the total bars; without it the first bar is the
        /// start and the last one the total.
        /// </summary>
        public BoundSeriesBuilder<T> AddWaterfall<TValue>(string name, Func<T, TValue> value,
            Func<T, bool>? isTotal = null, Action<SeriesBuilder>? configure = null) where TValue : struct, IConvertible
        {
            _series.AddWaterfall(name, Read(value), isTotal is null ? null : _items.ConvertAll(item => isTotal(item)), configure);
            return this;
        }

        /// <summary>
        /// Adds a <see cref="ChartType.Waterfall"/> series; <paramref name="value"/> reads its steps from
        /// the objects, with <c>null</c> for missing values. <paramref name="isTotal"/> marks the total bars; without it the first bar is the
        /// start and the last one the total.
        /// </summary>
        public BoundSeriesBuilder<T> AddWaterfall<TValue>(string name, Func<T, TValue?> value,
            Func<T, bool>? isTotal = null, Action<SeriesBuilder>? configure = null) where TValue : struct, IConvertible
        {
            _series.AddWaterfall(name, Read(value), isTotal is null ? null : _items.ConvertAll(item => isTotal(item)), configure);
            return this;
        }

        private List<double?> Read<TValue>(Func<T, TValue> value) where TValue : struct, IConvertible
        {
            if (value is null) throw new ArgumentNullException(nameof(value));
            return _items.ConvertAll(item => ChartSeriesBuilder.ToDouble<TValue>(value(item)));
        }

        private List<double?> Read<TValue>(Func<T, TValue?> value) where TValue : struct, IConvertible
        {
            if (value is null) throw new ArgumentNullException(nameof(value));
            return _items.ConvertAll(item => ChartSeriesBuilder.ToDouble(value(item)));
        }
    }
}
