# Troubleshooting & FAQ

Common questions, error messages, and rendering issues — with fixes.

---

## Rendering & display

### My chart shows no animation or hover effects
Animation and CSS hover are only emitted in **Animated** or **Interactive** render modes. If you called `.AsStatic()` (or nothing, in a context where static was applied), you get a plain SVG.

```csharp
.AsAnimated()   // SMIL animation + CSS hover, no JS
```

### The export menu / legend toggle / shared tooltips don't work
Those features rely on embedded JavaScript, which is only produced in **Interactive** mode:

```csharp
.AsInteractive()
    .ShowExportMenu()   // now the menu is functional
```

Interactive output is browser-only. For PDF or email, use `.AsStatic()`.

The tooltip of a single point needs no JavaScript and also works in **Animated** mode. If it doesn't show, check that the SVG is inline in the page: a chart loaded with `<img src=…>` doesn't react to the mouse. Lines and areas with `MarkerEnabled(false)` have no tooltips either, except lines and splines on a chart with a range selector.

### My tooltip suddenly shows a date or number above the value
From 2.3, tooltips on a numeric or time X axis state the X value. To get the old text back, set the format yourself:

```csharp
.Tooltip(t => t.Format("{label}: {value}"))
```

### I can't reach a point that lies under another one
Points at exactly the same place can't be told apart by the mouse. A shared tooltip lists all series at that X value:

```csharp
.AsInteractive()
    .Tooltip(t => t.EnableShared())
```

For points that are only close together, use **Interactive** mode with 2.3 or later: the dot nearest to the mouse reacts.

### The chart renders but is blank / tiny inside a PDF or email
PDF and email clients strip `<script>` and often ignore SMIL animation, so a chart that reveals itself via animation can appear empty. Use **Static** mode, which draws everything immediately:

```csharp
.AsStatic()
```

### My responsive chart exports as a 100 px thumbnail
A responsive chart uses `width="100%"`. When you rasterise it (PNG/PDF), give it an explicit size instead:

```csharp
.Size(800, 450)   // fixed pixels for raster/PDF export
```

### Fonts look different in an exported/shared image than on my page
An SVG loaded as an image (`<img src=...>`) is isolated and cannot see your page's `@font-face` rules — it falls back to a system font. For inline SVG (injected into the DOM) the page fonts apply. Set an explicit, widely-available `FontFamily` on the theme if you need consistent typography in isolated images.

### X-axis labels overlap or get cut off
Use `LabelLayout` to rotate, wrap, skip, or shrink dense labels:

```csharp
.LabelLayout(l => l.AutoRotate(45).AutoSkip())
```

Long horizontal **Bar** category labels widen the left gutter automatically; very long labels can still be wrapped with `.LabelLayout(l => l.Wrap(14))`.

Date axes (`XAxisDateTime`) thin their labels by rendered width automatically, so long formats such as `"dd-MMM-yyyy"` over many days stay legible and the axis always ends on the last date.

### Chart text looks too small
Axis labels default to 12px, axis titles to 13px and data labels to 11px. Axis and data-label text is never drawn below 10px. If text still looks small, check these in order:

1. **Display scaling.** An SVG rendered with `Size(900, …)` but shown in a 450px-wide container is drawn at half size, text included. Render at roughly the width it will be displayed at.
2. **`ChartTheme.FontScale`.** Raise it on a cloned theme, for example `theme.FontScale = 1.25`, to enlarge all text uniformly.
3. **Per-element sizes.** For example `DataLabel.FontSize(…)` or `Legend(l => l.ItemFontSize(…))`.

### Data labels overlap each other or a line
Labels are placed automatically to avoid other labels, line series and markers. Bar and column labels slide within their segment, and line labels move above, below or beside their marker. Overlap can only remain when there is no free space at all, typically when every label is wider than its column on a very dense chart. In that case:

- **Label less.** Show labels on fewer series: enable them per series with `cfg.DataLabel.Show()` instead of `ShowDataLabels()`.
- **Thin the data.** Widen the chart or show fewer categories.
- **Use tooltips.** Turn labels off and rely on tooltips in Animated/Interactive modes.

### Left Y-axis numbers don't match the bars
Fixed in 2.1.0 and 2.1.1. Version 2.0.0 sized the left axis from all series, including series on the secondary axis and the individual values of stacked series, so its tick labels could disagree with the bars. Version 2.1.0 still had the same kind of mismatch for bubble and waterfall charts, stacks with negative values, and some inverted or logarithmic axes. Upgrade to 2.1.1 or later.

---

## Data & series

### Some points are missing from my line/area
`null` entries in a `double?[]` are treated as gaps. Control the behaviour with `NullGap`:

```csharp
.AddLine("Sales", data, cfg => cfg.NullGap(GapPolicy.Connect))  // bridge the gap
// GapPolicy.Break (default) = leave a gap; GapPolicy.Zero = plot at 0
```

### My waterfall's first bar is invisible or wrong
Mark which bars are absolute totals with the `totals` array. The first bar is an absolute start bar (`0 → value`); intermediate bars are deltas; mark running totals with `true`:

```csharp
.AddWaterfall("P&L",
    new double?[] { 500, 800, -320, 980 },
    totals: new[] { true, false, false, true });
```

If you omit `totals`, the first bar is treated as an absolute start and the last as a total.

### Stacking has no effect
`StackNormal()` / `StackPercent()` apply to stackable types only: **Column**, **Bar**, **Area**, and **Line**. Stacking is ignored for Pie, Scatter, Gauge, etc.

### Scatter/bubble points look evenly spaced regardless of their X value
Plain numbers are spaced evenly, by their position in the series. Use `XYPoint` to give each point its own X value or date:

```csharp
.AddScatter("Reps", new[] { new XYPoint(120, 62), new XYPoint(95, 58) })
```

Lines, splines, areas and columns accept `XYPoint` too. Before 2.2, only **Bubble** charts (`BubblePoint(x, y, z)`) had a numeric X position.

### My line runs backwards
Points are joined in the order given. Sort the data by X value or date first. `AnalyzeDataQuality()` reports this as `UnsortedXValues`.

### Weekends and missing days take up space, or don't
`XAxisTime` spaces points by time, so days without data leave a gap. `XAxisDateTime` spaces them evenly and leaves none.

### The same chart renders to different text each time
Ids are numbered in the order charts are rendered. Set a fixed one to cache or compare the output:

```csharp
.Id("monthly-sales")   // charts on one page need different ids
```

### Values render with the wrong decimal/grouping format
Number formatting follows the chart culture. Set it explicitly:

```csharp
.Culture("de-DE")   // 1.234,56
```

This applies to every number drawn on the chart: axis ticks, data labels, tooltips and the data table. Before 2.1.1 it only reached the axis ticks. Coordinates in the SVG geometry always use invariant formatting.

---

## Exceptions

| Exception | Typical cause | Fix |
|---|---|---|
| `ArgumentOutOfRangeException` on `Size` | Width or height ≤ 0 | Pass positive pixel sizes, e.g. `Size(700, 400)`. |
| `ArgumentException` on `YAxis` | `min` ≥ `max` | Ensure `min < max`. |
| `ArgumentOutOfRangeException` on `Animate` | Duration ≤ 0 | Pass a positive millisecond value. |
| `ArgumentOutOfRangeException` on `FillOpacity` | Value outside `0.0`–`1.0` | Clamp to that range. |
| `ArgumentOutOfRangeException` on `MarkerSize` | Size ≤ 0 | Pass a positive radius. |
| `ArgumentException` on `XAxisFormat` | Empty/whitespace format | Provide a non-empty format string. |
| `FormatException` on `XAxisTime` | Invalid .NET date format | Use a valid format, e.g. `"d MMM yyyy"`. |
| `ArgumentException`: "puts numbers and dates on the same X axis" | `XYPoint` data mixes numbers and dates, or dates are combined with a bubble series | Use one of them for all points. |
| `ArgumentException` on `Id` | Id starts with a digit or contains other characters | Use letters, digits, `-` and `_`, starting with a letter or `_`. |
| `InvalidOperationException` on `Bind` | `X()` used with a type that has no X axis, such as Bar or Pie | Leave out `X()`, or bind that series separately. |
| `ArgumentException` on `ChartTheme.Custom(colors: [])` | Empty palette array | Provide at least one colour, or pass `null`. |
| `DirectoryNotFoundException` on `RenderToFile` | Target folder doesn't exist | Create the directory first. |
| `DataQualityException` on render | `ThrowOnDataQualityErrors()` + an `Error` finding | Inspect `GetLastDataQualityReport()` and fix the data, or remove the guard. |

### How do I see data-quality warnings without throwing?
```csharp
var report = ChartBuilder.Create()
    .Series(s => s.AddColumn("Sales", data))
    .AnalyzeDataQuality();   // or GetLastDataQualityReport() after a render

foreach (var w in report.Warnings)
    Console.WriteLine($"{w.Severity}: {w.Message}");
```

---

## Integration

### Blazor: my SVG shows as escaped text
Render it as raw markup:

```razor
@((MarkupString)ChartSvg)
```

### ASP.NET Core: what content type should I return?
```csharp
return Results.Content(svg, "image/svg+xml");   // Minimal API
return Content(svg, "image/svg+xml");           // Controller
```
Prefer `.AsStatic()` for endpoints consumed by unknown clients.

### Dependency injection: how do I register the builder?
```csharp
services.AddScoped<IChartBuilder>(_ => ChartBuilder.Create());
```
Each `ChartBuilder.Create()` is independent and stateful, so use a transient/scoped lifetime — never a singleton shared across requests.

### Can I reuse one configured builder for several charts?
Yes — build a base and `Fork()` (deep copy) per variant so mutations don't leak:

```csharp
var baseChart = ChartBuilder.Create().Title("Revenue").Size(700, 400)
    .Series(s => s.AddLine("2025", data));

string light = baseChart.RenderToSvg();
string dark  = baseChart.Fork().Theme(ChartTheme.Dark).RenderToSvg();
```

---

## Packaging & targets

### Which frameworks are supported?
`netstandard2.0`, `netstandard2.1`, `net6.0`, `net8.0`, and `net10.0`.

### Why are the async render methods missing?
`RenderToStreamAsync` / `RenderToFileAsync` / `RenderToHtmlFileAsync` are available only on **net6.0 and newer** targets. On `netstandard2.0`/`2.1`, use the synchronous `RenderToStream` / `RenderToFile`.

### Does the library pull in any third-party dependencies?
No. The library uses only the .NET base class library — nothing else is added to your dependency graph.

---

See also: [Getting Started](getting-started.md) · [Chart Types](chart-types.md) · [API Reference](api-reference.md) · [Advanced Features](advanced.md)
