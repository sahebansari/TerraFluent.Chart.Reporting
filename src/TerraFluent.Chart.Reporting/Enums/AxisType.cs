namespace TerraFluent.Chart.Reporting.Enums
{
    /// <summary>
    /// The scale type applied to an axis.
    /// </summary>
    public enum AxisType
    {
        /// <summary>Standard evenly-spaced linear scale (default).</summary>
        Linear,

        /// <summary>
        /// Logarithmic (base-10) scale. Tick marks and data positions are spaced by their
        /// logarithm so wide-ranging values compress into a readable range.
        /// Only positive values can be plotted; non-positive data is clamped to the axis floor.
        /// </summary>
        Logarithmic,

        /// <summary>
        /// Date/time labels for the X axis, with the points evenly spaced. Category labels are generated
        /// from <see cref="Models.Axis.DateTimeValues"/> using an automatically chosen (or explicit)
        /// date format, and dense labels are thinned so the axis stays readable. Use
        /// <see cref="Time"/> to space the points by the time between them.
        /// </summary>
        DateTime,

        /// <summary>
        /// Continuous time scale for the X axis: points are spaced by the time between them, and labels
        /// stand at round times such as the start of a month. A point's date comes from
        /// <see cref="Models.Series.XValues"/>, or from <see cref="Models.Axis.DateTimeValues"/> for a
        /// series without X values. Categories are ignored.
        /// </summary>
        Time
    }
}
