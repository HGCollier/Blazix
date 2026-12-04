using System.Globalization;
using Blazix.Charts;

namespace Blazix.Registry;

/// <summary>What a <see cref="ChartTooltipContent"/> <c>Formatter</c> gets for each item.</summary>
// ReSharper disable once NotAccessedPositionalProperty.Global
public sealed record ChartTooltipItem(object Value, string Name, TooltipPayloadEntry Item, int Index, IReadOnlyList<TooltipPayloadEntry> Payload);

/// <summary>Matches tooltip and legend items to the chart's config.</summary>
public static class ChartPayload
{
    /// <summary>
    /// The config of an item: under the value its <paramref name="key"/> field has (on the item, or its data point)
    /// when that's a string, else under <paramref name="key"/> itself. shadcn's <c>getPayloadConfigFromPayload</c>.
    /// </summary>
    public static ChartConfigItem? Config(ChartConfig config, TooltipPayloadEntry item, string key)
    {
        var fromItem = key switch
        {
            "name" => item.Name,
            "dataKey" => item.DataKey,
            "color" => item.Color,
            "fill" => item.Fill,
            "value" => item.Value as string,
            _ => null,
        };
        var configKey = fromItem ?? item.GetPayloadValue(key) as string ?? key;
        return config.TryGetValue(configKey, out var found) ? found : config.GetValueOrDefault(key);
    }

    /// <summary>The config of a legend item, by the same rules.</summary>
    public static ChartConfigItem? Config(ChartConfig config, LegendPayloadEntry item, string key)
    {
        var fromItem = key switch
        {
            "value" => item.Value,
            "dataKey" => item.DataKey,
            "color" => item.Color,
            _ => null,
        };
        var configKey = fromItem ?? item.GetPayloadValue(key) as string ?? key;
        return config.TryGetValue(configKey, out var found) ? found : config.GetValueOrDefault(key);
    }

    /// <summary>A value as JavaScript's <c>toLocaleString()</c> writes it: numbers grouped, up to three decimals.</summary>
    public static string Format(object value) => value switch
    {
        double or float or decimal or int or long or short or byte or uint or ulong or ushort or sbyte =>
            Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("#,##0.###", CultureInfo.CurrentCulture),
        _ => Convert.ToString(value, CultureInfo.CurrentCulture) ?? "",
    };
}
