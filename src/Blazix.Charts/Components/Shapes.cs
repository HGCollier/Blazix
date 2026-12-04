using Blazix.Charts.Core;
using Blazix.Charts.Engine;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Blazix.Charts;

/// <summary>SVG presentation attributes shared by the shape components.</summary>
public abstract class SvgShape : ComponentBase
{
    [Parameter] public string? Fill { get; set; }
    [Parameter] public double? FillOpacity { get; set; }
    [Parameter] public string? Stroke { get; set; }
    [Parameter] public double? StrokeWidth { get; set; }
    [Parameter] public string? StrokeDasharray { get; set; }
    [Parameter] public double? StrokeDashoffset { get; set; }
    [Parameter] public string? Class { get; set; }

    /// <summary>Any other SVG attributes.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal SvgAttributes Presentation(string baseClass)
    {
        var attrs = new SvgAttributes();
        attrs.Merge(AdditionalAttributes);
        attrs.Set("fill", Fill);
        attrs.Set("fill-opacity", FillOpacity);
        attrs.Set("stroke", Stroke);
        attrs.Set("stroke-width", StrokeWidth);
        attrs.Set("stroke-dasharray", StrokeDasharray);
        attrs.Set("stroke-dashoffset", StrokeDashoffset);
        var extra = attrs.TryGetValue("class", out var c) ? c as string : null;
        attrs["class"] = Classes.Join(baseClass, extra, Class);
        return attrs;
    }
}

/// <summary>A rectangle, with rounded corners (<c>Rectangle</c> in recharts). Draws a bar.</summary>
public sealed class Rectangle : SvgShape
{
    [Parameter] public double X { get; set; }
    [Parameter] public double Y { get; set; }
    [Parameter] public double Width { get; set; }
    [Parameter] public double Height { get; set; }
    [Parameter] public RectRadius Radius { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (!double.IsFinite(X) || !double.IsFinite(Y) || !double.IsFinite(Width) || !double.IsFinite(Height) || Width == 0 || Height == 0)
        {
            return;
        }
        var attrs = Presentation("recharts-rectangle");
        attrs.Set("x", JsNumber.Round4(X)).Set("y", JsNumber.Round4(Y)).Set("width", JsNumber.Round4(Width))
            .Set("height", JsNumber.Round4(Height));
        if (Radius.Corners is null)
        {
            attrs.Set("radius", Radius.All);
        }
        attrs["d"] = Shapes.RectanglePath(X, Y, Width, Height, Radius.Corners, Radius.All);
        builder.OpenElement(0, "path");
        builder.AddMultipleAttributes(1, attrs);
        builder.CloseElement();
    }
}

/// <summary>A ring or pie slice (<c>Sector</c> in recharts). Draws a pie slice or radial bar.</summary>
public sealed class Sector : SvgShape
{
    [Parameter] public double Cx { get; set; }
    [Parameter] public double Cy { get; set; }
    [Parameter] public double InnerRadius { get; set; }
    [Parameter] public double OuterRadius { get; set; }
    [Parameter] public double StartAngle { get; set; }
    [Parameter] public double EndAngle { get; set; }

    /// <summary>Rounds the corners: pixels, or a percentage of the ring's thickness.</summary>
    [Parameter] public Length? CornerRadius { get; set; }

    [Parameter] public bool ForceCornerRadius { get; set; }
    [Parameter] public bool CornerIsExternal { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var d = Shapes.SectorPath(Cx, Cy, InnerRadius, OuterRadius, StartAngle, EndAngle, CornerRadius?.Raw, ForceCornerRadius, CornerIsExternal);
        if (d is null)
        {
            return;
        }
        var attrs = Presentation("recharts-sector");
        attrs["d"] = d;
        builder.OpenElement(0, "path");
        builder.AddMultipleAttributes(1, attrs);
        builder.CloseElement();
    }
}

/// <summary>A circle at a data point (<c>Dot</c> in recharts).</summary>
public sealed class Dot : SvgShape
{
    [Parameter] public double? Cx { get; set; }
    [Parameter] public double? Cy { get; set; }
    [Parameter] public double? R { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Cx is not { } cx || Cy is not { } cy || R is not { } r || double.IsNaN(cx) || double.IsNaN(cy) || double.IsNaN(r))
        {
            return;
        }
        var attrs = Presentation("recharts-dot");
        attrs.Set("cx", cx).Set("cy", cy).Set("r", r);
        builder.OpenElement(0, "circle");
        builder.AddMultipleAttributes(1, attrs);
        builder.CloseElement();
    }
}

/// <summary>A line through points, with a curve (<c>Curve</c> in recharts).</summary>
public sealed class Curve : SvgShape
{
    [Parameter] public IReadOnlyList<ChartPoint>? Points { get; set; }
    [Parameter] public CurveType Type { get; set; } = CurveType.Linear;
    [Parameter] public ChartLayout? Layout { get; set; }
    [Parameter] public bool ConnectNulls { get; set; }

    /// <summary>A path to draw instead of the points.</summary>
    [Parameter] public string? Path { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var d = Points is { Count: > 0 }
            ? Shapes.CurvePath(Type, [.. Points.Select(p => new NullablePoint(p.X, p.Y))], Layout, ConnectNulls)
            : Path;
        if (d is null && Points is not { Count: > 0 })
        {
            return;
        }
        var attrs = Presentation("recharts-curve");
        attrs.Set("d", d);
        builder.OpenElement(0, "path");
        builder.AddMultipleAttributes(1, attrs);
        builder.CloseElement();
    }
}

/// <summary>A legend or scatter symbol (<c>Symbols</c> in recharts).</summary>
public sealed class Symbols : SvgShape
{
    [Parameter] public double Cx { get; set; }
    [Parameter] public double Cy { get; set; }
    [Parameter] public double Size { get; set; } = 64;
    [Parameter] public LegendType Type { get; set; } = LegendType.Circle;

    /// <summary>Whether <see cref="Size"/> is the symbol's diameter (true) or its area (false, the default).</summary>
    [Parameter] public bool SizeIsDiameter { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var attrs = Presentation("recharts-symbols");
        attrs["transform"] = $"translate({JsNumber.Format(Cx)}, {JsNumber.Format(Cy)})";
        attrs.Set("d", Shapes.SymbolPath(Type, Size, SizeIsDiameter));
        builder.OpenElement(0, "path");
        builder.AddMultipleAttributes(1, attrs);
        builder.CloseElement();
    }
}

/// <summary>
/// SVG text that can wrap to a width, anchor vertically and rotate (<c>Text</c> in recharts). Wrapping measures words
/// in the browser, so it applies once the chart is interactive.
/// </summary>
public sealed class Text : SvgShape
{
    [CascadingParameter] internal ChartContext? Chart { get; set; }

    /// <summary>The text.</summary>
    [Parameter] public string? Value { get; set; }

    [Parameter] public double X { get; set; }
    [Parameter] public double Y { get; set; }
    [Parameter] public double? Dx { get; set; }
    [Parameter] public double? Dy { get; set; }

    /// <summary>Wraps the text to this width.</summary>
    [Parameter] public double? Width { get; set; }

    [Parameter] public double Angle { get; set; }
    [Parameter] public TextAnchor TextAnchor { get; set; } = TextAnchor.Start;
    [Parameter] public VerticalAnchor VerticalAnchor { get; set; } = VerticalAnchor.End;
    [Parameter] public string LineHeight { get; set; } = "1em";
    [Parameter] public string CapHeight { get; set; } = "0.71em";
    [Parameter] public bool ScaleToFit { get; set; }
    [Parameter] public bool BreakAll { get; set; }
    [Parameter] public int? MaxLines { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var context = Chart ?? new ChartContext();
        var lines = TextLayout.WordsByLines(context, Value, Width, ScaleToFit, BreakAll, MaxLines);
        Render(builder, Presentation("recharts-text"), lines, X + (Dx ?? 0), Y + (Dy ?? 0), Angle, TextAnchor, VerticalAnchor,
            LineHeight, CapHeight, ScaleToFit, Width, BreakAll, Fill ?? "#808080");
    }

    internal static void Render(RenderTreeBuilder builder, SvgAttributes attrs, IReadOnlyList<TextLine> lines, double x, double y,
        double angle, TextAnchor textAnchor, VerticalAnchor verticalAnchor, string lineHeight, string capHeight, bool scaleToFit,
        double? width, bool breakAll, string fill)
    {
        if (lines.Count == 0 || !double.IsFinite(x) || !double.IsFinite(y))
        {
            return;
        }
        var startDy = TextLayout.StartDy(verticalAnchor, lines.Count, lineHeight, capHeight);
        var transforms = new List<string>();
        if (scaleToFit && lines[0].Width is { } lineWidth && width is { } w)
        {
            transforms.Add($"scale({JsNumber.Format(w / lineWidth)})");
        }
        else if (scaleToFit)
        {
            transforms.Add("scale(1)");
        }
        if (angle != 0)
        {
            transforms.Add($"rotate({JsNumber.Format(angle)}, {JsNumber.Format(x)}, {JsNumber.Format(y)})");
        }
        if (transforms.Count > 0)
        {
            attrs["transform"] = string.Join(' ', transforms);
        }
        attrs.Set("x", x).Set("y", y);
        attrs["text-anchor"] = textAnchor.ToString().ToLowerInvariant();
        attrs["fill"] = fill.Contains("url", StringComparison.Ordinal) ? "#808080" : fill;
        builder.OpenElement(0, "text");
        builder.AddMultipleAttributes(1, attrs);
        for (var i = 0; i < lines.Count; i++)
        {
            var words = string.Join(breakAll ? "" : " ", lines[i].Words);
            builder.OpenElement(2, "tspan");
            builder.SetKey($"{words}-{i}");
            builder.AddAttribute(3, "x", JsNumber.Format(x));
            builder.AddAttribute(4, "dy", i == 0 ? startDy : lineHeight);
            builder.AddContent(5, words);
            builder.CloseElement();
        }
        builder.CloseElement();
    }
}

/// <summary>clsx: joins the non-empty class names.</summary>
internal static class Classes
{
    public static string Join(params string?[] names) => string.Join(' ', names.Where(n => !string.IsNullOrWhiteSpace(n)));
}
