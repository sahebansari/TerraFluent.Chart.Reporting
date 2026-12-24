using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>
/// Reads positions back out of a rendered SVG so tests can assert that a mark sits where the axis
/// labels say it should, instead of only checking that some text is present.
/// Use with <c>AsStatic()</c>: marks then carry their final geometry and no tooltip copies exist.
/// </summary>
internal sealed class SvgGeometry
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private readonly XElement _root;

    private SvgGeometry(XElement root) => _root = root;

    internal static SvgGeometry Parse(string svg) => new(XDocument.Parse(svg).Root!);

    internal readonly record struct Tick(double Value, double Position);

    internal readonly record struct Box(double X, double Y, double Width, double Height)
    {
        internal double Right => X + Width;
        internal double Bottom => Y + Height;
        internal double CenterX => X + Width / 2;
    }

    // ── Plot area ─────────────────────────────────────────────────────────────

    /// <summary>The plot rectangle, taken from the chart's clip path.</summary>
    internal Box Plot => ToBox(_root.Descendants(Svg + "clipPath").First().Element(Svg + "rect")!);

    /// <summary>Height of the whole drawing in SVG units.</summary>
    internal double Height => Num(_root, "height");

    // ── Axis ticks ────────────────────────────────────────────────────────────

    /// <summary>Numeric tick labels left of the plot, with the Y pixel each one marks.</summary>
    internal List<Tick> LeftTicks => Ticks("end", "y", offset: -4, t => Num(t, "x") < Plot.X);

    /// <summary>Numeric tick labels right of the plot (secondary axis), with their Y pixel.</summary>
    internal List<Tick> RightTicks => Ticks("start", "y", offset: -4, t => Num(t, "x") > Plot.Right);

    /// <summary>Numeric tick labels under the plot, with their X pixel.</summary>
    internal List<Tick> BottomTicks => Ticks("middle", "x", offset: 0, t => Num(t, "y") > Plot.Bottom);

    /// <summary>Every label under the plot with the X pixel it is centred on, whatever it says.</summary>
    internal List<(string Text, double X)> BottomLabels =>
        Texts("axis-label").Where(t => Num(t, "y") > Plot.Bottom && Num(t, "x") >= Plot.X - 1)
            .Select(t => (t.Value, Num(t, "x"))).ToList();

    private List<Tick> Ticks(string anchor, string coordinate, double offset, Func<XElement, bool> where)
    {
        var ticks = new List<Tick>();
        foreach (var t in Texts("axis-label"))
            if ((string?)t.Attribute("text-anchor") == anchor && where(t) && TryParseLabel(t.Value, out double v))
                ticks.Add(new Tick(v, Num(t, coordinate) + offset));
        return ticks;
    }

    /// <summary>Projects <paramref name="value"/> to a pixel through the outermost two ticks.</summary>
    internal static double Project(List<Tick> ticks, double value, bool log = false)
    {
        Assert.True(ticks.Count >= 2, $"Expected at least two numeric ticks but found {ticks.Count}.");
        var lo = ticks.MinBy(t => t.Value);
        var hi = ticks.MaxBy(t => t.Value);
        double S(double v) => log ? Math.Log10(v) : v;
        return lo.Position + (S(value) - S(lo.Value)) / (S(hi.Value) - S(lo.Value)) * (hi.Position - lo.Position);
    }

    internal double Y(double value, bool log = false) => Project(LeftTicks, value, log);
    internal double YRight(double value) => Project(RightTicks, value);
    internal double X(double value) => Project(BottomTicks, value);

    // ── Marks ─────────────────────────────────────────────────────────────────

    /// <summary>Bubbles, and circles clipped to the plot such as annotations.</summary>
    internal List<(double Cx, double Cy, double R)> Circles =>
        _root.Descendants(Svg + "circle")
            .Where(c => c.Attribute("clip-path") != null || (string?)c.Attribute("fill-opacity") == "0.7").Select(c => (Num(c, "cx"), Num(c, "cy"), Num(c, "r"))).ToList();

    /// <summary>Every circle of the drawing, clipped to the plot or not: dots, bubbles, line markers.</summary>
    internal List<(double Cx, double Cy, double R)> Dots =>
        _root.Descendants(Svg + "circle").Select(c => (Num(c, "cx"), Num(c, "cy"), Num(c, "r"))).ToList();

    /// <summary>
    /// Bar-like marks (columns, bars, ranges) in drawing order. A segment with rounded corners is
    /// drawn as a path, so it is reported by its bounding box.
    /// </summary>
    internal List<Box> Rects => Clipped("rect", "path").Select(e =>
    {
        if (e.Name.LocalName == "rect") return ToBox(e);
        var p = Points((string)e.Attribute("d")!);
        double x = p.Min(v => v.X), y = p.Min(v => v.Y);
        return new Box(x, y, p.Max(v => v.X) - x, p.Max(v => v.Y) - y);
    }).ToList();

    /// <summary>Vertices of each clipped path, in drawing order.</summary>
    internal List<List<(double X, double Y)>> Paths =>
        Clipped("path").Select(p => Points((string)p.Attribute("d")!)).ToList();

    private IEnumerable<XElement> Clipped(params string[] names) =>
        _root.Descendants().Where(e => names.Contains(e.Name.LocalName) && e.Attribute("clip-path") != null);

    // ── Generic access ────────────────────────────────────────────────────────

    internal IEnumerable<XElement> Elements(string name) => _root.Descendants(Svg + name);

    internal IEnumerable<XElement> Texts(string cssClass) =>
        _root.Descendants(Svg + "text").Where(t => (string?)t.Attribute("class") == cssClass);

    internal IEnumerable<XElement> Lines(string cssClass) =>
        _root.Descendants(Svg + "line").Where(t => (string?)t.Attribute("class") == cssClass);

    internal static double Num(XElement e, string attribute) =>
        double.Parse((string)e.Attribute(attribute)!, CultureInfo.InvariantCulture);

    private static Box ToBox(XElement r) =>
        new(Num(r, "x"), Num(r, "y"), Num(r, "width"), Num(r, "height"));

    private static List<(double X, double Y)> Points(string d) =>
        // Drop arc radii and flags ("A3.0,3.0 0 0 1 x,y"), keeping only the end point.
        Regex.Matches(Regex.Replace(d, @"A\S+ \S+ \S+ \S+ ", "L"), @"(-?\d+(?:\.\d+)?)[, ](-?\d+(?:\.\d+)?)")
            .Select(m => (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                          double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
            .ToList();

    /// <summary>Parses a tick label such as <c>1.5k</c>, <c>-20</c>, <c>75%</c>.</summary>
    private static bool TryParseLabel(string text, out double value)
    {
        string s = text.Trim().TrimEnd('%');
        double scale = 1;
        if (s.EndsWith('k')) { scale = 1_000; s = s[..^1]; }
        else if (s.EndsWith('M')) { scale = 1_000_000; s = s[..^1]; }
        bool ok = double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        value *= scale;
        return ok;
    }

    // ── Assertions ────────────────────────────────────────────────────────────

    /// <summary>Asserts two pixel positions agree to within half a pixel (SVG output has one decimal).</summary>
    internal static void SamePixel(double expected, double actual, string what = "position") =>
        Assert.True(Math.Abs(expected - actual) <= 0.5,
            FormattableString.Invariant($"{what}: expected {expected:F1}px but was {actual:F1}px."));
}
