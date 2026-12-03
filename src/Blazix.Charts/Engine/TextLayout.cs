using System.Text.RegularExpressions;
using Blazix.Charts.Core;

namespace Blazix.Charts.Engine;

/// <summary>A line of text, as recharts' <c>Text</c> breaks it.</summary>
internal sealed record TextLine(IReadOnlyList<string> Words, double? Width);

/// <summary>recharts' text measuring and layout: <c>getTicks</c> (dropping overlapping tick labels) and <c>Text</c>'s word wrapping.</summary>
internal static partial class TextLayout
{
    [GeneratedRegex(@"[ \f\n\r\t\v  ]+")]
    private static partial Regex BreakingSpaces();

    private static double AngledWidth(double width, double height, double angle)
    {
        var normalized = (angle % 180 + 180) % 180;
        var radians = normalized * Math.PI / 180;
        var threshold = Math.Atan(height / width);
        var angled = radians > threshold && radians < Math.PI - threshold
            ? height / Math.Sin(radians)
            : width / Math.Cos(radians);
        return Math.Abs(angled);
    }

    private static bool IsVisible(int sign, double tickPosition, Func<double> getSize, double start, double end)
    {
        if (sign * tickPosition < sign * start || sign * tickPosition > sign * end)
        {
            return false;
        }
        var size = getSize();
        return sign * (tickPosition - sign * size / 2 - start) >= 0 && sign * (tickPosition + sign * size / 2 - end) <= 0;
    }

    private static List<TickItem> EveryNth(IReadOnlyList<TickItem> ticks, int n)
    {
        if (n < 1)
        {
            return [];
        }
        if (n == 1)
        {
            return ticks.ToList();
        }
        var result = new List<TickItem>();
        for (var i = 0; i < ticks.Count; i += n)
        {
            result.Add(ticks[i]);
        }
        return result;
    }

    /// <summary>recharts' <c>getTicks</c>: the ticks whose labels fit, per the axis' interval.</summary>
    public static IReadOnlyList<TickItem> GetTicks(
        ChartContext ctx, IReadOnlyList<TickItem>? ticks, bool showTick, AxisInterval interval, double minTickGap,
        AxisSide side, Func<object?, int, string>? tickFormatter, string? unit, double angle,
        (double X, double Y, double Width, double Height) viewBox, string fontKey)
    {
        if (ticks is not { Count: > 0 } || !showTick)
        {
            return [];
        }
        if (interval.Every is { } every)
        {
            return EveryNth(ticks, every + 1);
        }
        if (!ctx.IsInteractive)
        {
            // recharts measures nothing while rendering on the server, and shows every tick.
            return EveryNth(ticks, 1);
        }
        var isWidth = side.IsHorizontal();
        var unitSize = !string.IsNullOrEmpty(unit) && isWidth ? ctx.MeasureText(unit, fontKey) : (0, 0);
        double TickSize(TickItem content, int index)
        {
            var value = tickFormatter is not null ? tickFormatter(content.Value, index) : JsNumber.ToDisplayString(content.Value);
            var size = ctx.MeasureText(value, fontKey);
            return isWidth ? AngledWidth(size.Width + unitSize.Item1, size.Height + unitSize.Item2, angle) : size.Height;
        }
        var sign = ticks.Count >= 2 ? JsNumber.Sign(ticks[1].Coordinate - ticks[0].Coordinate) : 1;
        double start, end;
        if (sign == 1)
        {
            start = isWidth ? viewBox.X : viewBox.Y;
            end = isWidth ? viewBox.X + viewBox.Width : viewBox.Y + viewBox.Height;
        }
        else
        {
            start = isWidth ? viewBox.X + viewBox.Width : viewBox.Y + viewBox.Height;
            end = isWidth ? viewBox.X : viewBox.Y;
        }
        return interval.Mode switch
        {
            AxisIntervalMode.EquidistantPreserveStart => EquidistantStart(sign, start, end, TickSize, ticks, minTickGap),
            AxisIntervalMode.EquidistantPreserveEnd => EquidistantEnd(sign, start, end, TickSize, ticks, minTickGap),
            AxisIntervalMode.PreserveStart or AxisIntervalMode.PreserveStartEnd => TicksStart(sign, start, end, TickSize, ticks, minTickGap, interval.Mode == AxisIntervalMode.PreserveStartEnd).Where(t => t.IsShow).ToList(),
            _ => TicksEnd(sign, start, end, TickSize, ticks, minTickGap).Where(t => t.IsShow).ToList(),
        };
    }

    private static List<TickItem> TicksEnd(int sign, double start, double end, Func<TickItem, int, double> getTickSize, IReadOnlyList<TickItem> ticks, double minTickGap)
    {
        var result = ticks.ToList();
        var len = result.Count;
        for (var i = len - 1; i >= 0; i--)
        {
            var initial = result[i];
            double? size = null;
            var index = i;
            double GetSize() => size ??= getTickSize(initial, index);
            TickItem entry;
            if (i == len - 1)
            {
                var gap = sign * (initial.Coordinate + sign * GetSize() / 2 - end);
                entry = initial with { TickCoord = gap > 0 ? initial.Coordinate - gap * sign : initial.Coordinate };
            }
            else
            {
                entry = initial with { TickCoord = initial.Coordinate };
            }
            result[i] = entry;
            if (IsVisible(sign, entry.TickCoord.Value, GetSize, start, end))
            {
                end = entry.TickCoord.Value - sign * (GetSize() / 2 + minTickGap);
                result[i] = entry with { IsShow = true };
            }
        }
        return result;
    }

    private static List<TickItem> TicksStart(int sign, double start, double end, Func<TickItem, int, double> getTickSize, IReadOnlyList<TickItem> ticks, double minTickGap, bool preserveEnd)
    {
        var result = ticks.ToList();
        var len = result.Count;
        if (preserveEnd && len > 0)
        {
            var tail = ticks[len - 1];
            var tailSize = getTickSize(tail, len - 1);
            var tailGap = sign * (tail.Coordinate + sign * tailSize / 2 - end);
            tail = tail with { TickCoord = tailGap > 0 ? tail.Coordinate - tailGap * sign : tail.Coordinate };
            result[len - 1] = tail;
            if (IsVisible(sign, tail.TickCoord.Value, () => tailSize, start, end))
            {
                end = tail.TickCoord.Value - sign * (tailSize / 2 + minTickGap);
                result[len - 1] = tail with { IsShow = true };
            }
        }
        var count = preserveEnd ? len - 1 : len;
        for (var i = 0; i < count; i++)
        {
            var initial = result[i];
            double? size = null;
            var index = i;
            double GetSize() => size ??= getTickSize(initial, index);
            TickItem entry;
            if (i == 0)
            {
                var gap = sign * (initial.Coordinate - sign * GetSize() / 2 - start);
                entry = initial with { TickCoord = gap < 0 ? initial.Coordinate - gap * sign : initial.Coordinate };
            }
            else
            {
                entry = initial with { TickCoord = initial.Coordinate };
            }
            result[i] = entry;
            if (IsVisible(sign, entry.TickCoord.Value, GetSize, start, end))
            {
                start = entry.TickCoord.Value + sign * (GetSize() / 2 + minTickGap);
                result[i] = entry with { IsShow = true };
            }
        }
        return result;
    }

    private static IReadOnlyList<TickItem> EquidistantStart(int sign, double initialStart, double end, Func<TickItem, int, double> getTickSize, IReadOnlyList<TickItem> ticks, double minTickGap)
    {
        var index = 0;
        var stepsize = 1;
        var start = initialStart;
        while (stepsize <= ticks.Count)
        {
            if (index >= ticks.Count)
            {
                return EveryNth(ticks, stepsize);
            }
            var entry = ticks[index];
            var i = index;
            double? size = null;
            double GetSize() => size ??= getTickSize(entry, i);
            var isShow = index == 0 || IsVisible(sign, entry.Coordinate, GetSize, start, end);
            if (!isShow)
            {
                index = 0;
                start = initialStart;
                stepsize += 1;
            }
            else
            {
                start = entry.Coordinate + sign * (GetSize() / 2 + minTickGap);
                index += stepsize;
            }
        }
        return [];
    }

    private static IReadOnlyList<TickItem> EquidistantEnd(int sign, double initialStart, double end, Func<TickItem, int, double> getTickSize, IReadOnlyList<TickItem> ticks, double minTickGap)
    {
        var len = ticks.Count;
        for (var stepsize = 1; stepsize <= len; stepsize++)
        {
            var offset = (len - 1) % stepsize;
            var start = initialStart;
            var ok = true;
            for (var index = offset; index < len; index += stepsize)
            {
                var entry = ticks[index];
                var i = index;
                double? size = null;
                double GetSize() => size ??= getTickSize(entry, i);
                var isShow = index == offset || IsVisible(sign, entry.Coordinate, GetSize, start, end);
                if (!isShow)
                {
                    ok = false;
                    break;
                }
                start = entry.Coordinate + sign * (GetSize() / 2 + minTickGap);
            }
            if (ok)
            {
                var final = new List<TickItem>();
                for (var index = offset; index < len; index += stepsize)
                {
                    final.Add(ticks[index]);
                }
                return final;
            }
        }
        return [];
    }

    // ------------------------------------------------------------------ Text

    private sealed class LineBuilder
    {
        public List<string> Words { get; } = [];
        public double Width { get; set; }
    }

    private static (List<(string Word, double Width)> Words, double SpaceWidth) WordWidths(ChartContext ctx, string text, bool breakAll, string fontKey)
    {
        var words = breakAll ? text.Select(c => c.ToString()).ToArray() : BreakingSpaces().Split(text);
        var measured = words.Select(w => (w, ctx.MeasureText(w, fontKey).Width)).ToList();
        var spaceWidth = breakAll ? 0 : ctx.MeasureText(" ", fontKey).Width;
        return (measured, spaceWidth);
    }

    private static List<LineBuilder> Calculate(IEnumerable<(string Word, double Width)> words, double? lineWidth, double spaceWidth, bool scaleToFit)
    {
        var result = new List<LineBuilder>();
        foreach (var (word, width) in words)
        {
            var current = result.Count > 0 ? result[^1] : null;
            if (current is not null && (lineWidth is null || scaleToFit || current.Width + width + spaceWidth < lineWidth))
            {
                current.Words.Add(word);
                current.Width += width + spaceWidth;
            }
            else
            {
                var line = new LineBuilder { Width = width };
                line.Words.Add(word);
                result.Add(line);
            }
        }
        return result;
    }

    /// <summary>recharts' <c>getWordsByLines</c>: wraps at <paramref name="width"/> when given, else one line.</summary>
    public static IReadOnlyList<TextLine> WordsByLines(ChartContext ctx, string? text, double? width, bool scaleToFit, bool breakAll, int? maxLines, string fontKey = "")
    {
        if ((width is not null || scaleToFit) && ctx.IsInteractive)
        {
            var source = text ?? "";
            var (words, spaceWidth) = WordWidths(ctx, source, breakAll, fontKey);
            var original = Calculate(words, width, spaceWidth, scaleToFit);
            if (maxLines is { } max && !scaleToFit)
            {
                bool Overflows(List<LineBuilder> lines) => lines.Count > max || lines.Max(l => l.Width) > (width ?? double.PositiveInfinity);
                if (Overflows(original))
                {
                    var start = 0;
                    var end = source.Length - 1;
                    var iterations = 0;
                    List<LineBuilder>? trimmed = null;
                    (bool, List<LineBuilder>) Check(int index)
                    {
                        var temp = (index >= 0 ? source[..Math.Min(index, source.Length)] : source[..Math.Max(0, source.Length + index)]) + "…";
                        var (w, s) = WordWidths(ctx, temp, breakAll, fontKey);
                        var lines = Calculate(w, width, s, scaleToFit);
                        return (Overflows(lines), lines);
                    }
                    while (start <= end && iterations <= source.Length - 1)
                    {
                        var middle = (start + end) / 2;
                        var (prevOverflows, result) = Check(middle - 1);
                        var (middleOverflows, _) = Check(middle);
                        if (!prevOverflows && !middleOverflows)
                        {
                            start = middle + 1;
                        }
                        if (prevOverflows && middleOverflows)
                        {
                            end = middle - 1;
                        }
                        if (!prevOverflows && middleOverflows)
                        {
                            trimmed = result;
                            break;
                        }
                        iterations++;
                    }
                    original = trimmed ?? original;
                }
            }
            return original.Select(l => new TextLine(l.Words, l.Width)).ToList();
        }
        var all = text is null ? [] : BreakingSpaces().Split(text);
        return [new TextLine(all, null)];
    }

    /// <summary>The <c>dy</c> of a text's first line, by its vertical anchor (recharts' <c>Text</c>).</summary>
    public static string StartDy(VerticalAnchor anchor, int lineCount, string lineHeight = "1em", string capHeight = "0.71em") => anchor switch
    {
        VerticalAnchor.Start => CssCalc.Reduce($"calc({capHeight})"),
        VerticalAnchor.Middle => CssCalc.Reduce($"calc({JsNumber.Format((lineCount - 1) / 2.0)} * -{lineHeight} + ({capHeight} / 2))"),
        _ => CssCalc.Reduce($"calc({lineCount - 1} * -{lineHeight})"),
    };
}
