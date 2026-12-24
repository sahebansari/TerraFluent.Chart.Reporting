using System;

namespace TerraFluent.Chart.Reporting.Models
{
    /// <summary>
    /// A data point with its own position on the X axis, given as a number or a date. Points are
    /// spaced by that position instead of evenly.
    /// </summary>
    public readonly struct XYPoint
    {
        // Day zero of OLE Automation dates, so X values match DateTime.ToOADate(). That method itself
        // rejects early dates and counts the time of day backwards before 1900.
        private static readonly DateTime DayZero = new DateTime(1899, 12, 30);

        /// <summary>Position on the X axis. A date counts in days, like <see cref="DateTime.ToOADate"/>.</summary>
        public double X { get; }

        /// <summary>Value on the Y axis; <c>null</c> leaves a gap.</summary>
        public double? Y { get; }

        /// <summary><c>true</c> when the point was created from a date.</summary>
        public bool IsDate { get; }

        /// <summary>Creates a point at a numeric X position.</summary>
        public XYPoint(double x, double? y)
        {
            X = x;
            Y = y;
            IsDate = false;
        }

        /// <summary>
        /// Creates a point at a date or time. Its time zone is not converted: the chart shows the
        /// date and time as given.
        /// </summary>
        public XYPoint(DateTime x, double? y)
        {
            X = ToX(x);
            Y = y;
            IsDate = true;
        }

        internal static double ToX(DateTime date) => (date.Ticks - DayZero.Ticks) / (double)TimeSpan.TicksPerDay;

        /// <summary>The date at an axis position, rounded to the millisecond and kept within the supported years.</summary>
        internal static DateTime ToDate(double x)
        {
            if (!(x > ToX(DateTime.MinValue))) return DateTime.MinValue;
            if (x >= ToX(DateTime.MaxValue)) return DateTime.MaxValue;
            long milliseconds = (long)Math.Round(x * 86_400_000.0);
            return new DateTime(DayZero.Ticks + milliseconds * TimeSpan.TicksPerMillisecond);
        }
    }
}
