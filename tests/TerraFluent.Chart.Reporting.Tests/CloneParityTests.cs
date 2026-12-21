using System.Collections;
using System.Globalization;
using System.Reflection;
using TerraFluent.Chart.Reporting.Builder;
using TerraFluent.Chart.Reporting.Models;
using Xunit;

namespace TerraFluent.Chart.Reporting.Tests;

/// <summary>
/// <c>Fork()</c>, <c>Clone()</c> and <c>Build()</c> promise a full, independent copy. These tests fill
/// every public option by reflection, so an option added later is covered without editing the test.
/// </summary>
public class CloneParityTests
{
    // Themes are shared by design (see ChartOptions.Clone).
    private static readonly Type[] SharedByDesign = { typeof(ChartTheme), typeof(CultureInfo) };

    [Fact]
    public void Fork_CopiesEveryOption()
    {
        var original = Populated();
        AssertSameValues(original.GetOptions(), original.Fork().GetOptions());
    }

    [Fact]
    public void Build_CopiesEveryOption()
    {
        var original = Populated();
        AssertSameValues(original.GetOptions(), original.Build());
    }

    [Fact]
    public void Fork_SharesNoMutableState()
    {
        var original = Populated();
        AssertNoSharedReferences(original.GetOptions(), original.Fork().GetOptions());
    }

    [Fact]
    public void Fork_KeepsHiddenCredits()
    {
        string svg = ChartBuilder.Create().HideCredits()
            .Series(s => s.AddLine("L", new double[] { 1, 2 }))
            .Fork().RenderToSvg();

        Assert.DoesNotContain(CreditsOptions.BrandText, svg);
    }

    [Fact]
    public void Fork_KeepsGlobalDataLabelsAndDataQualityGuard()
    {
        var fork = ChartBuilder.Create().ShowDataLabels().ThrowOnDataQualityErrors().Fork();

        fork.Series(s => s.AddLine("L", new double[] { 1, 2 }));
        Assert.True(fork.GetOptions().Series[0].DataLabel.Enabled);

        fork.Series(s => s.AddLine("Empty", Array.Empty<double>()));
        Assert.Throws<DataQualityException>(() => fork.RenderToSvg());
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static ChartBuilder Populated()
    {
        var builder = ChartBuilder.Create();
        Fill(builder.GetOptions(), depth: 0);
        return builder;
    }

    private static IEnumerable<PropertyInfo> Properties(Type t) =>
        t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
         .Where(p => p.CanRead && p.GetIndexParameters().Length == 0);

    private static bool IsModel(Type t) =>
        t.IsClass && t.Namespace == typeof(ChartOptions).Namespace && !SharedByDesign.Contains(t);

    /// <summary>Sets every option to something other than its default.</summary>
    private static void Fill(object target, int depth)
    {
        foreach (var p in Properties(target.GetType()))
        {
            object? current = p.GetValue(target);
            if (current is IDictionary map)
            {
                // Drill-down charts nest whole ChartOptions objects; one level is enough.
                if (depth < 6) map[0] = new ChartOptions { SyncGroup = "nested" };
            }
            else if (current is IList list)
            {
                if (list.IsFixedSize) continue;
                Type item = p.PropertyType.GetGenericArguments()[0];
                list.Add(Sample(item, null, depth + 1));
            }
            else if (IsModel(p.PropertyType) && current != null)
            {
                Fill(current, depth + 1);
            }
            else if (p.SetMethod is { IsPublic: true })
            {
                p.SetValue(target, Sample(p.PropertyType, current, depth + 1));
            }
        }
    }

    private static object? Sample(Type type, object? current, int depth)
    {
        Type t = Nullable.GetUnderlyingType(type) ?? type;
        if (t == typeof(string)) return "sample";
        if (t == typeof(bool)) return !(current as bool? ?? false);
        if (t == typeof(int)) return (current as int? ?? 0) + 7;
        if (t == typeof(double)) return (current as double? ?? 0) + 0.5;
        if (t == typeof(TimeSpan)) return TimeSpan.FromSeconds(9);
        if (t == typeof(DateTime)) return new DateTime(2024, 2, 29);
        if (t == typeof(CultureInfo)) return CultureInfo.GetCultureInfo("de-DE");
        if (t == typeof(ChartTheme)) return ChartTheme.Dark;
        if (t.IsEnum) return Enum.GetValues(t).Cast<object>().First(v => !v.Equals(current));
        if (t == typeof(ChartOptions)) return new ChartOptions { SyncGroup = "nested" };

        if (t.IsValueType)
        {
            object boxed = Activator.CreateInstance(t)!;
            Fill(boxed, depth);
            return boxed;
        }

        object instance = Activator.CreateInstance(t)!;
        Fill(instance, depth);
        return instance;
    }

    private static void AssertSameValues(object? expected, object? actual, string path = "options")
    {
        if (expected is null || actual is null)
        {
            Assert.True(expected is null && actual is null, $"{path}: expected {expected ?? "null"}, got {actual ?? "null"}");
            return;
        }

        Type t = expected.GetType();
        if (expected is string || t.IsPrimitive || t.IsEnum || expected is TimeSpan || expected is DateTime || SharedByDesign.Contains(t))
        {
            Assert.True(expected.Equals(actual), $"{path}: expected '{expected}', got '{actual}'");
            return;
        }
        if (expected is IDictionary em)
        {
            var am = (IDictionary)actual;
            Assert.True(em.Count == am.Count, $"{path}: expected {em.Count} entries, got {am.Count}");
            foreach (object key in em.Keys) AssertSameValues(em[key], am[key], $"{path}[{key}]");
            return;
        }
        if (expected is IList el)
        {
            var al = (IList)actual;
            Assert.True(el.Count == al.Count, $"{path}: expected {el.Count} items, got {al.Count}");
            for (int i = 0; i < el.Count; i++) AssertSameValues(el[i], al[i], $"{path}[{i}]");
            return;
        }
        foreach (var p in Properties(t))
            AssertSameValues(p.GetValue(expected), p.GetValue(actual), $"{path}.{p.Name}");
    }

    private static void AssertNoSharedReferences(object? a, object? b, string path = "options")
    {
        if (a is null || b is null || a is string || a.GetType().IsValueType || SharedByDesign.Contains(a.GetType())) return;

        // An instance with no settable state cannot be changed through either copy.
        bool mutable = a is IList { IsReadOnly: false } or IDictionary
            || Properties(a.GetType()).Any(p => p.SetMethod is { IsPublic: true });
        Assert.False(mutable && ReferenceEquals(a, b), $"{path} is the same object in both builders");

        if (a is IDictionary am)
        {
            foreach (object key in am.Keys) AssertNoSharedReferences(am[key], ((IDictionary)b)[key], $"{path}[{key}]");
            return;
        }
        if (a is IList al)
        {
            for (int i = 0; i < Math.Min(al.Count, ((IList)b).Count); i++)
                AssertNoSharedReferences(al[i], ((IList)b)[i], $"{path}[{i}]");
            return;
        }
        foreach (var p in Properties(a.GetType()))
            AssertNoSharedReferences(p.GetValue(a), p.GetValue(b), $"{path}.{p.Name}");
    }
}
