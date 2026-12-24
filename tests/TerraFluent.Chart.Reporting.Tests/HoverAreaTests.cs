using System.Globalization;
using System.Text.RegularExpressions;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>Which part of a chart opens the tooltip of a point.</summary>
public class HoverAreaTests
{
    private static ChartBuilder Chart() => ChartBuilder.Create().Size(700, 400).HideLegend();

    private static double[] HitRadii(string svg)
        => Regex.Matches(svg, "<circle [^>]*r=\"([^\"]+)\" class=\"hit-area\"").Cast<Match>()
            .Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();

    private static string Rule(string svg, string selector)
        => Regex.Match(svg, Regex.Escape(selector) + @"\s*\{([^}]*)\}").Groups[1].Value;

    /// <summary>The box of every point is always there, only invisible; it must not take the mouse.</summary>
    [Fact]
    public void HiddenTooltip_DoesNotReactToTheMouse()
    {
        string svg = Chart().AsAnimated().Series(s => s.AddLine("s", new double[] { 1, 2 })).RenderToSvg();
        foreach (string part in new[] { ".tooltip-bg", ".tooltip-text", ".tooltip-bullet", ".crosshair-x", ".hover-band" })
        {
            Assert.Contains("pointer-events: none", Rule(svg, part));
        }
    }

    /// <summary>A growing area would hold on to the point when the mouse moves to the next one.</summary>
    [Fact]
    public void HoverArea_KeepsItsSizeOnHover()
    {
        string svg = Chart().AsAnimated().Series(s => s.AddLine("s", new double[] { 1, 2 })).RenderToSvg();
        Assert.DoesNotMatch(@"[\s{]r:\s*\d", Rule(svg, ".data-point circle.hit-area"));
        Assert.DoesNotMatch(@"[\s{]r:\s*\d", Rule(svg, ".data-point:hover circle.hit-area"));
    }

    [Fact]
    public void SmallDots_HaveAnAreaLargeEnoughToHit()
    {
        Assert.Equal(new double[] { 8, 8 }, HitRadii(Chart().AsAnimated().Series(s => s.AddLine("s", new double[] { 1, 2 })).RenderToSvg()));
        Assert.Equal(new double[] { 8, 8 }, HitRadii(Chart().AsAnimated().Series(s => s.AddScatter("s", new double[] { 1, 2 })).RenderToSvg()));
    }

    [Fact]
    public void LargeDots_ReactOverTheirWholeSurface()
    {
        Assert.Equal(new double[] { 14, 14 }, HitRadii(Chart().AsAnimated()
            .Series(s => s.AddLine("s", new double[] { 1, 2 }, c => c.MarkerSize(14))).RenderToSvg()));
        Assert.Equal(new double[] { 14, 14 }, HitRadii(Chart().AsAnimated()
            .Series(s => s.AddScatter("s", new double[] { 1, 2 }, c => c.MarkerSize(14))).RenderToSvg()));
    }

    [Fact]
    public void Bubbles_ReactOverTheirWholeSurface()
    {
        var points = new[] { new BubblePoint(1, 1, 5), new BubblePoint(2, 3, 90), new BubblePoint(3, 2, 40) };
        var drawn = SvgGeometry.Parse(Chart().AsStatic().Series(s => s.AddBubble("s", points)).RenderToSvg()).Dots.Select(d => d.R).ToArray();
        var hit = HitRadii(Chart().AsInteractive().Series(s => s.AddBubble("s", points)).RenderToSvg());

        Assert.Equal(drawn.Length, hit.Length);
        for (int i = 0; i < hit.Length; i++) Assert.Equal(Math.Max(8, drawn[i]), hit[i], 1);
    }

    /// <summary>Choosing among overlapping dots needs the script; how it behaves is checked in a browser.</summary>
    [Fact]
    public void NearestDot_IsChosenInInteractiveModeOnly()
    {
        string Svg(ChartBuilder chart) => chart.Series(s => s.AddScatter("s", new double[] { 1, 2 })).RenderToSvg();
        Assert.Contains("elementsFromPoint", Svg(Chart().AsInteractive()));
        Assert.DoesNotContain("elementsFromPoint", Svg(Chart().AsAnimated()));
    }
}
