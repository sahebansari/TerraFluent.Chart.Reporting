# Changelog

All notable changes to TerraFluent.Chart.Reporting are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project
uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- The NuGet package's project link now opens the product page at
  <https://terrafluent.dev/chart/>. The source link still opens GitHub.

## [2.3.0] — 2026-12-24

Tooltips on numeric and time X axes now say where a point is. No public type or member is added or
removed, and Static charts look the same as in 2.2.0.

### Added

- **`{x}` in tooltip formats.** `Format`, `HeaderFormat` and `PointFormat` replace it with the category,
  X value or date of the point.

### Changed

- **Tooltips show the X value.** On a numeric or time X axis, the tooltip of a single point shows its X
  value or date above the series and value. Tooltips with their own `Format`, `HeaderFormat` or
  `PointFormat` stay as they are, and so do charts with categories.

### Fixed

- **Tooltips open only at their point.** The hidden tooltip box of each point also reacted to the mouse,
  so tooltips opened well above a point and covered the points next to it.
- **The hover area fits the mark.** Bubbles and large dots react over their whole surface. The area no
  longer grows on hover, which held on to the point when moving to the next one; the ring gets bolder
  instead.
- **Crowded dots.** In Interactive mode, the dot nearest to the mouse reacts where hover areas overlap.
- The documented `{series}` token is replaced by the series name instead of being shown as text.
- The header line of a tooltip is bold, as intended, and the colour square is level with its text.

## [2.2.0] — 2026-12-24

This release adds API; nothing is removed. Charts that don't use the new API look the same as in
2.1.1, except for the bubble, scatter and dumbbell charts described under Changed and Fixed.

### Added

- **Numeric X axis.** Points can carry their own X value: `AddLine`, `AddSpline`, `AddArea`,
  `AddColumn` and `AddScatter` accept `XYPoint` data. Points are spaced by X instead of evenly, and
  series with different X values share one axis.
- **Time axis.** Points with dates are spaced by the time between them, so missing days leave a gap.
  Labels stand at round times, such as the start of a month, and follow the chart's culture.
  - `XYPoint` data with dates turns the time axis on by itself.
  - `XAxisTime(dates)` gives the dates for series that only have values. It works with every vertical
    chart type, including candlestick, waterfall, range and box-plot charts.
  - `XAxisTime(format)` sets the label format.
  - Mixing numbers and dates on one axis throws an `ArgumentException`.
  - `XAxisDateTime()` still spaces its points evenly.
- **The whole chart follows X.** Stacks, shared tooltips and the data table match points by X value.
  Plot bands, plot lines, annotations, trend lines and the range selector use the same scale.
- **Data binding.** `Bind(items, b => …)` reads categories, X values and series from your own objects.
- **Any numeric type.** Series that take a list of numbers accept `int`, `long`, `decimal`, `float` and
  the other numeric types, with or without `null`. No conversion to `double` is needed.
- **Fitted Y axis.** `YAxisStartAtZero(false)` and `YAxis2StartAtZero(false)` fit the axis to the data,
  so small changes in large values stay visible. Stacked and waterfall charts always include zero.
- **Fixed ids.** `Id("sales")` sets the id of the SVG and the prefix of every id in it. The same chart
  then renders to exactly the same text every time, so it can be cached or compared.
- **Data quality checks.** `AnalyzeDataQuality()` reports points without a usable X value or date, and
  joined points that are not in X order.

### Changed

These apply to bubble charts whose X axis has no categories:

- **Bubbles mixed with other series.** Lines, columns and other series now use the bubbles' X axis: a
  point without an X value stands at its index (0, 1, 2, …). Before, they were spread over the whole
  width and didn't match the axis. Give them `XYPoint` data to place them.
- **Axis labels.** The X axis is labelled even when no tick interval is set.
- **Description.** The accessible description states the range of the X axis.

### Fixed

- Scatter dots, bubbles and dumbbell dots at the edge of the plot are drawn whole instead of being cut
  off. On tall charts, the plot moves down or gets narrower where a large bubble needs the room, and
  the SVG can get slightly taller.
- The X-axis title no longer overlaps the legend when a long chart title wraps.

## [2.1.1] — 2026-12-21

Correctness fixes only: no API is added, changed or removed. Several charts were drawn wrongly and
now look different, so re-check any pixel-exact snapshots after upgrading.

### Fixed

- **Marks now line up with their axis.** Every series, plot band, plot line and annotation uses the
  same scale as the tick labels. These cases were off:
  - Bubble charts with several series, categories, an inverted or logarithmic axis, or a secondary
    axis. All bubble series now also share one size scale.
  - Stacked columns, bars and areas with negative values, an inverted axis or a logarithmic axis.
  - Waterfall charts, whose axis was sized from the single steps instead of the running total.
  - Columns, areas, ranges, plot bands and annotations on an inverted axis.
  - Candlestick, OHLC and box plots on a logarithmic axis.
  - X-axis ticks and annotations on charts without categories.
- **Bar charts match column charts.**
  - `ShowDataLabels()` labels bars.
  - Bars honour the tick interval, the display culture, hidden axes, and logarithmic or inverted axes.
  - Axes and grid lines are drawn once, behind the bars, instead of once per series.
  - Stacked bars honour an explicit range and show axis titles, plot lines and percent signs.
  - A hidden series no longer reserves a slot or stretches the axis, in bar and column charts alike.
- **`Fork()` and `Clone()` copy everything.** Several options were left behind, among them
  `HideCredits()`, axis types, the data table and the culture. Copies, including those from `Build()`,
  no longer share Gantt, Sankey or Parliament items with the original.
- **Data table.**
  - Values are exact. They were rounded to one decimal, so 0.04 was listed as 0.0.
  - Values follow the chart culture and the series' data-label format.
  - When there are more than 30 rows, a note says how many are missing.
  - The table lists the longest series when there are no categories, leaves no blank strip when there
    is nothing to list, and does not overlap the range selector.
- **Tooltips and clicks (Interactive mode).**
  - `OnPointClick` receives the exact value. It used to be parsed from the abbreviated tooltip text,
    so 1,234,567 arrived as 1.2.
  - Points can be clicked with tooltips turned off, in every chart type that has them.
  - Shared and synchronised tooltips show the same text as the normal tooltip, and ranges show both
    ends.
  - Drill-down, synchronised tooltips, the range selector and Parliament tooltips work with names that
    contain quotes, backslashes, `&` or `]]>`. Such names used to break the script or the whole SVG.
  - The range selector redraws lines on the chart's own scale, including logarithmic, inverted and
    secondary axes, and respects the gap policy.
- **Culture.** `Culture()` now applies to data labels, tooltips, the data table and the accessible
  description, not only to axis ticks.
- **Fractions are no longer rounded to one decimal.** This affected opacities, gradient stops,
  animation durations, and gauge and ring arcs: a fill opacity of 0.25 was drawn as 0.3.
- **Tick labels are exact and distinct.** Close ticks no longer show the same rounded number, and very
  small ones no longer read 0. A tick interval far too small for its range is capped at 1,000 ticks
  instead of drawing every one of possibly millions.
- **Gantt task names.** Names longer than about 10 characters were cut off at the left edge. The
  left margin now widens to fit the longest name, up to 45% of the chart width, as it already does
  for horizontal bar charts. Charts with names of 8 characters or fewer look the same as before.
- **Title and subtitle alignment.** `Align` was ignored; `"left"` and `"right"` now work.
- **Chinese, Japanese and Korean text.** Full-width characters are measured at their real width, so
  labels, legends, titles and tooltips no longer overlap or run off the chart.
- **NaN and infinity.** They are treated as missing without shifting later points to another
  category, and rendering no longer changes the options passed in.
- **Data quality checks.**
  - `AnalyzeDataQuality()` no longer reports bubble, range, Gantt and similar series as empty, so they
    work with `ThrowOnDataQualityErrors()`.
  - Dates that share a label, such as "Jan 2026", are no longer reported as duplicate categories.

### Internal

- The tests run on net6.0, net8.0 and net10.0, and against both netstandard builds. Reference pictures
  in `tests/TerraFluent.Chart.Reporting.Tests/Golden` catch unintended changes to the look of a chart.

## [2.1.0] — 2026-10-11

This release adds API and changes visual defaults; nothing is removed or broken. Charts look
different, though: bars are capped at 64px, text is larger, and labels avoid each other. Re-check
any pixel-exact snapshots after upgrading.

### Added

- **Multi-colour bars.** `SeriesBuilder.ColorByPoint(params string[] colors)` gives every bar of a
  non-stacked Column or Bar series its own colour. It uses the theme palette, or your own colours
  cycled in order. `ColorByPoint(bool)` toggles it. Also available as `Series.ColorByPoint` and
  `Series.PointColors`.
- **Collision-aware data labels.** On cartesian charts, data labels avoid each other, line series
  and point markers:
  - Column and bar labels slide along their own segment.
  - Labels above a column can step up one tier, or drop just inside the column top.
  - Line and spline labels move above, below or beside their marker.
- **Benchmarks.** `LargeChartBenchmarks` covers large and label-heavy charts. The benchmarks project
  also gains `quick` (seconds-long timing table) and `profile` (allocation by type) modes. See
  `tests/TerraFluent.Chart.Reporting.Benchmarks/README.md`.
- Sample charts **#103 Daily Sales** (date axis with `dd-MMM-yyyy` labels over 22 days) and
  **#104 Multi-Colour Bars**.

### Changed

- **Bar thickness.** Each column or bar is at most **64px** thick and centred in its category slot.
  In grouped charts the cap applies to each bar.
- **Rounded corners.** The corner radius (`BorderRadius`, or 3px under `ModernStyle`) now rounds only
  the bar's free end: the top of a positive column, the right end of a positive bar. The base stays
  square, and in a stack only the outermost segment is rounded. Rounded bars render as `<path>`
  instead of `<rect rx>`.
- **Larger default text.** Axis tick labels are now 12px (was 11px), axis titles 13px (was 12px) and
  data labels 11px (was 10px). `LabelLayoutOptions.MaxFontSize` now defaults to 12.
- **10px readability floor.** Axis labels, axis titles and data labels are never drawn below 10px.
  This applies under a `FontScale` below 1, under label auto-scaling, and to an explicit
  `DataLabel.FontSize`.
- **Date axes.** Labels are thinned by their rendered width, like category axes, so long formats no
  longer overlap. The final date is always shown, and the crowded label just before it is dropped.

### Fixed

- **Left Y-axis range.** The left Y-axis tick labels didn't match the plotted bars in two cases:
  - With a secondary axis, series bound with `OnSecondaryAxis()` were included in the left axis's
    range.
  - With stacking, the axis used the largest single value instead of the stack totals.

  Axis ticks, series, plot bands, plot lines and annotations now share one range.
- **Auto-scaled axis labels.** They had no visible effect: the size was emitted as a `font-size`
  attribute, which the `.axis-label` CSS rule overrides. It is now emitted as an inline style.
- **Pie connector docs.** The documentation now describes the outside-label connector as it is
  drawn: a leader line with a short horizontal bend.

### Performance

Rendering output is byte-for-byte unchanged by these optimisations; all 104 sample charts were
verified identical.

- **Label layout.** It now uses a spatial index and a single-pass placeholder substitution, where it
  used to run all-pairs checks and rescan the whole SVG once per label:
  - A 2,000-point labelled line: **9.5 s → ~150 ms**, and 2.6 GB → 18 MB allocated.
  - Stacked 3×300 columns with labels: **1.9 s → ~45 ms**.
- **No label bookkeeping when labels are off.** When no visible series shows data labels, no
  label-related work is done.
- **Number formatting.** Path and marker coordinates are written without intermediate strings on
  `netstandard2.1` and later. A 50,000-point static line: 148 → ~91 ms, and 80 → ~34 MB allocated.
- **Output methods.** `RenderToStream` / `RenderToStreamAsync` encode through a 16 KB buffer
  instead of allocating one byte array the size of the SVG. `RenderToHtml` avoids extra full copies
  of the SVG.

## [2.0.0] — 2026-09-14

First public release on nuget.org. It renders 26 chart types through a fluent API in three modes:
Static, Animated (SMIL) and Interactive (JS). It ships with 18 built-in themes, modern styling and
zero external dependencies, and targets `netstandard2.0`, `netstandard2.1`, `net6.0`, `net8.0` and
`net10.0`.

[2.3.0]: https://github.com/sahebansari/TerraFluent.Chart.Reporting/compare/v2.2.0...v2.3.0
[2.2.0]: https://github.com/sahebansari/TerraFluent.Chart.Reporting/compare/v2.1.1...v2.2.0
[2.1.1]: https://github.com/sahebansari/TerraFluent.Chart.Reporting/compare/v2.1.0...v2.1.1
[2.1.0]: https://github.com/sahebansari/TerraFluent.Chart.Reporting/compare/v2.0.0...v2.1.0
[2.0.0]: https://github.com/sahebansari/TerraFluent.Chart.Reporting/releases/tag/v2.0.0
