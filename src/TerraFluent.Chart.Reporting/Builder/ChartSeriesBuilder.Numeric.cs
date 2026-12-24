using System;
using System.Collections.Generic;
using System.Globalization;
using TerraFluent.Chart.Reporting.Enums;

namespace TerraFluent.Chart.Reporting.Builder
{
    // Overloads for data that is not double: int, long, decimal, float and so on. They convert each
    // value and call the double? overload, so both forms behave the same.
    public sealed partial class ChartSeriesBuilder
    {
        /// <summary>Adds a <see cref="ChartType.Line"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddLine<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddLine(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Line"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddLine<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddLine(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Spline"/> (smooth curve) series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddSpline<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddSpline(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Spline"/> (smooth curve) series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddSpline<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddSpline(name, ToDoubles(data), configure);

        /// <summary>Adds an <see cref="ChartType.Area"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddArea<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddArea(name, ToDoubles(data), configure);

        /// <summary>Adds an <see cref="ChartType.Area"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddArea<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddArea(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Column"/> (vertical bar) series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddColumn<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddColumn(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Column"/> (vertical bar) series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddColumn<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddColumn(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Bar"/> (horizontal) series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddBar<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddBar(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Bar"/> (horizontal) series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddBar<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddBar(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Scatter"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddScatter<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddScatter(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Scatter"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddScatter<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddScatter(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Pie"/> (or donut) series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddPie<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddPie(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Pie"/> (or donut) series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddPie<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddPie(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Radar"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddRadar<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddRadar(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Radar"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddRadar<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddRadar(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Funnel"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddFunnel<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddFunnel(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Funnel"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddFunnel<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddFunnel(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Treemap"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddTreemap<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddTreemap(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Treemap"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddTreemap<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddTreemap(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Stream"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddStream<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddStream(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Stream"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddStream<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => AddStream(name, ToDoubles(data), configure);

        /// <summary>Adds a series of the chart's primary type from data of any numeric type.</summary>
        public ChartSeriesBuilder Add<T>(string name, IEnumerable<T> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => Add(name, ToDoubles(data), configure);

        /// <summary>Adds a series of the chart's primary type from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder Add<T>(string name, IEnumerable<T?> data, Action<SeriesBuilder>? configure = null)
            where T : struct, IConvertible
            => Add(name, ToDoubles(data), configure);

        /// <summary>Adds a <see cref="ChartType.Waterfall"/> series from data of any numeric type.</summary>
        public ChartSeriesBuilder AddWaterfall<T>(string name, IEnumerable<T> data,
            IEnumerable<bool>? totals = null, Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddWaterfall(name, ToDoubles(data), totals, configure);

        /// <summary>Adds a <see cref="ChartType.Waterfall"/> series from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddWaterfall<T>(string name, IEnumerable<T?> data,
            IEnumerable<bool>? totals = null, Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddWaterfall(name, ToDoubles(data), totals, configure);

        /// <summary>Adds a linear-regression line from data of any numeric type.</summary>
        public ChartSeriesBuilder AddLinearRegression<T>(string name, IEnumerable<T> sourceData,
            Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddLinearRegression(name, ToDoubles(sourceData), configure);

        /// <summary>Adds a linear-regression line from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddLinearRegression<T>(string name, IEnumerable<T?> sourceData,
            Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddLinearRegression(name, ToDoubles(sourceData), configure);

        /// <summary>Adds a moving-average line from data of any numeric type.</summary>
        public ChartSeriesBuilder AddMovingAverage<T>(string name, IEnumerable<T> sourceData,
            int period = 3, Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddMovingAverage(name, ToDoubles(sourceData), period, configure);

        /// <summary>Adds a moving-average line from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddMovingAverage<T>(string name, IEnumerable<T?> sourceData,
            int period = 3, Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddMovingAverage(name, ToDoubles(sourceData), period, configure);

        /// <summary>Adds an exponential-smoothing line from data of any numeric type.</summary>
        public ChartSeriesBuilder AddExponentialSmoothing<T>(string name, IEnumerable<T> sourceData,
            double alpha = 0.3, Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddExponentialSmoothing(name, ToDoubles(sourceData), alpha, configure);

        /// <summary>Adds an exponential-smoothing line from data of any numeric type, with <c>null</c> for missing values.</summary>
        public ChartSeriesBuilder AddExponentialSmoothing<T>(string name, IEnumerable<T?> sourceData,
            double alpha = 0.3, Action<SeriesBuilder>? configure = null) where T : struct, IConvertible
            => AddExponentialSmoothing(name, ToDoubles(sourceData), alpha, configure);

        private static List<double?> ToDoubles<T>(IEnumerable<T> data) where T : struct, IConvertible
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            var values = new List<double?>();
            foreach (T v in data) values.Add(ToDouble<T>(v));
            return values;
        }

        private static List<double?> ToDoubles<T>(IEnumerable<T?> data) where T : struct, IConvertible
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            var values = new List<double?>();
            foreach (T? v in data) values.Add(ToDouble(v));
            return values;
        }

        internal static double? ToDouble<T>(T? value) where T : struct, IConvertible
        {
            if (!value.HasValue) return null;
            T v = value.GetValueOrDefault();
            TypeCode type = v.GetTypeCode();
            if (type < TypeCode.SByte || type > TypeCode.Decimal)
                throw new ArgumentException($"{typeof(T).Name} values cannot be drawn. Use a numeric type for the data.");
            return v.ToDouble(CultureInfo.InvariantCulture);
        }
    }
}
