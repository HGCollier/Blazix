using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Blazix.Charts.Core;

/// <summary>
/// Reads a data point's fields by name, as <c>dataKey</c> in recharts does with lodash's <c>get</c>. A key matches a
/// property exactly, else ignoring case (so <c>DataKey="desktop"</c> reads a <c>Desktop</c> property), or a dictionary key.
/// Dotted keys (<c>"a.b"</c>) walk into nested objects, dictionaries and JSON objects.
/// </summary>
internal sealed class DataAccessor
{
    private readonly Dictionary<string, Func<object, object?>> _properties;

    private DataAccessor(Dictionary<string, Func<object, object?>> properties) => _properties = properties;

    private static readonly ConcurrentDictionary<Type, DataAccessor> Cache = new();

    public static DataAccessor For<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>() =>
        Cache.GetOrAdd(typeof(T), static _ => Create(typeof(T)));

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "A nested type's properties survive trimming only if the app uses them; a trimmed one reads as missing.")]
    private static DataAccessor ForNested(object item) => Cache.GetOrAdd(item.GetType(), static (_, item) => Create(item.GetType()), item);

    private static DataAccessor Create([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
    {
        var properties = new Dictionary<string, Func<object, object?>>(StringComparer.Ordinal);
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || property.GetMethod is null)
            {
                continue;
            }
            properties[property.Name] = property.GetValue;
        }
        return new DataAccessor(properties);
    }

    /// <summary>The field <paramref name="key"/> of <paramref name="item"/>, or null when it has none.</summary>
    public object? Get(object? item, string key)
    {
        if (item is null)
        {
            return null;
        }
        if (TryGetDirect(item, key, out var value))
        {
            return value;
        }
        if (!key.Contains('.', StringComparison.Ordinal))
        {
            return null;
        }
        var current = item;
        var accessor = this;
        foreach (var part in key.Split('.'))
        {
            if (current is null || !accessor.TryGetDirect(current, part, out current))
            {
                return null;
            }
            accessor = current is null ? this : ForNested(current);
        }
        return current;
    }

    private bool TryGetDirect(object item, string key, out object? value)
    {
        switch (item)
        {
            case IReadOnlyDictionary<string, object?> ro when ro.TryGetValue(key, out value):
                return true;
            case IDictionary<string, object?> rw when rw.TryGetValue(key, out value):
                return true;
            case IDictionary dict when dict.Contains(key):
                value = dict[key];
                return true;
            case JsonElement { ValueKind: JsonValueKind.Object } json when json.TryGetProperty(key, out var property):
                value = DataAccess.FromJson(property);
                return true;
        }
        if (_properties.TryGetValue(key, out var getter))
        {
            value = getter(item);
            return true;
        }
        foreach (var (name, get) in _properties)
        {
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
            {
                value = get(item);
                return true;
            }
        }
        value = null;
        return false;
    }
}

/// <summary>A chart's data: its points and how to read them.</summary>
internal sealed class ChartData
{
    public static readonly ChartData Empty = new([], DataAccessor.For<object>());

    private ChartData(IReadOnlyList<object?> items, DataAccessor accessor)
    {
        Items = items;
        Accessor = accessor;
    }

    public IReadOnlyList<object?> Items { get; }
    public DataAccessor Accessor { get; }
    public int Count => Items.Count;

    public static ChartData From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T>? data) =>
        data is null ? Empty : new ChartData([.. data.Cast<object?>()], DataAccessor.For<T>());

    public object? Get(object? item, DataKey? key) => key?.Read(item, Accessor);
}

/// <summary>A data key: a field name, or a function of the data point (<c>dataKey</c> in recharts).</summary>
internal sealed class DataKey(string? name, Func<object?, object?>? function) : IEquatable<DataKey>
{
    public string? Name { get; } = name;
    private Func<object?, object?>? Function { get; } = function;

    public static DataKey? Of(string? name, Func<object?, object?>? function) =>
        name is null && function is null ? null : new DataKey(name, function);

    public object? Read(object? item, DataAccessor accessor)
    {
        if (item is null)
        {
            return null;
        }
        if (Function is not null)
        {
            return Function(item);
        }
        return Name is null ? null : accessor.Get(item, Name);
    }

    public bool Equals(DataKey? other) => other is not null
        && (ReferenceEquals(this, other) || (Name == other.Name && Equals(Function, other.Function)));

    public override bool Equals(object? obj) => Equals(obj as DataKey);
    public override int GetHashCode() => HashCode.Combine(Name, Function);
    public override string ToString() => Name ?? "";
}

internal static class DataAccess
{
    /// <summary>A value that is a [low, high] pair (ranged areas and bars), or null.</summary>
    public static (double Low, double High)? AsRange(object? value)
    {
        switch (value)
        {
            case null or string:
                return null;
            case ITuple { Length: 2 } tuple when JsNumber.IsNumber(tuple[0]) && JsNumber.IsNumber(tuple[1]):
                return (JsNumber.ToNumber(tuple[0]), JsNumber.ToNumber(tuple[1]));
            case IList { Count: 2 } list when JsNumber.IsNumber(list[0]) && JsNumber.IsNumber(list[1]):
                return (JsNumber.ToNumber(list[0]), JsNumber.ToNumber(list[1]));
            default:
                return null;
        }
    }

    /// <summary>Whether a value is an array (JavaScript's <c>Array.isArray</c>), as opposed to a single value.</summary>
    public static bool IsArray(object? value) => value is not string and (IList or ITuple);

    /// <summary>The items of an array value.</summary>
    public static IReadOnlyList<object?> Items(object? value) => value switch
    {
        ITuple tuple => Enumerable.Range(0, tuple.Length).Select(i => tuple[i]).ToArray(),
        IList list => list.Cast<object?>().ToArray(),
        _ => [value],
    };

    public static object? FromJson(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Number => element.GetDouble(),
        JsonValueKind.String => element.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Array => element.EnumerateArray().Select(FromJson).ToArray(),
        JsonValueKind.Object => element,
        _ => null,
    };
}
