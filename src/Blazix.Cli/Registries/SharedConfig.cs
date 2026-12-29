using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blazix.Cli.Registries;

/// <summary>
/// A registry:base item's <c>config</c>: what init writes into a new project's blazix.json, and the base color and menu accent of
/// its theme.css. Null for what the base leaves to init's options and defaults.
/// </summary>
internal sealed record SharedConfig(string? Style = null, string? IconLibrary = null, string? BaseColor = null, string? MenuColor = null, string? MenuAccent = null, bool? Rtl = null)
{
    private static readonly string[] Fields = ["style", "iconLibrary", "baseColor", "menuColor", "menuAccent", "rtl"];

    /// <param name="config">The item's <c>config</c>.</param>
    /// <param name="fail">Called for each problem.</param>
    public static SharedConfig Read(JsonObject config, Action<string, string?> fail)
    {
        foreach (var (key, _) in config.Where(field => !Fields.Contains(field.Key)))
        {
            fail($"config's \"{key}\" isn't a setting a base can have", $"Use {string.Join(", ", Fields)}, as in blazix.json.");
        }
        bool? rtl = config["rtl"]?.GetValueKind() switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
        if (rtl is null && config["rtl"] is not null)
        {
            fail("config's \"rtl\" isn't true or false", null);
        }
        return new SharedConfig(Text("style", Styles.Pick), Text("iconLibrary", Icons.Library), Text("baseColor", Theme.PickBaseColor),
            Text("menuColor", Styles.PickMenuColor), Text("menuAccent", Theme.PickMenuAccent), rtl);

        string? Text(string key, Func<string, string> pick)
        {
            if (config[key] is not { } node)
            {
                return null;
            }
            if (node is not JsonValue value || !value.TryGetValue<string>(out var text))
            {
                fail($"config's \"{key}\" isn't text", null);
                return null;
            }
            try
            {
                return pick(text);
            }
            catch (CliException ex)
            {
                fail($"config: {ex.Message}", null);
                return null;
            }
        }
    }

    /// <summary>This config with another's settings over it.</summary>
    public SharedConfig With(SharedConfig over) => new(over.Style ?? Style, over.IconLibrary ?? IconLibrary, over.BaseColor ?? BaseColor,
        over.MenuColor ?? MenuColor, over.MenuAccent ?? MenuAccent, over.Rtl ?? Rtl);

    /// <summary>The settings a blazix.json has otherwise, for people: <c>style lyra</c>.</summary>
    public List<string> Differences(JsonObject blazixJson)
    {
        var settings = new (string Key, string? Value, string Default)[]
        {
            ("style", Style, Styles.Default), ("iconLibrary", IconLibrary, Icons.Library(null)), ("baseColor", BaseColor, ThemeChoices.Default.BaseColor),
            ("menuColor", MenuColor, Styles.DefaultMenuColor), ("menuAccent", MenuAccent, ThemeChoices.Default.MenuAccent),
            ("rtl", Rtl?.ToString().ToLowerInvariant(), "false"),
        };
        return [.. settings.Where(setting => setting.Value is not null && setting.Value != (blazixJson[setting.Key]?.ToString() ?? setting.Default))
            .Select(setting => $"{setting.Key} {setting.Value}")];
    }
}
