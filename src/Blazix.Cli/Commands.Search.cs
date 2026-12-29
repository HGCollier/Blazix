using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Blazix.Cli.Registries;

namespace Blazix.Cli;

/// <summary>Finding items and reading them before adding: search and view.</summary>
internal static partial class Commands
{
    private const int DescriptionLength = 80;

    /// <summary>shadcn's search: the items of the registries given, or of Blazix's own and the ones blazix.json names.</summary>
    public static int Search(Options options)
    {
        var names = NamedRegistries(options);
        var registries = options.Items.Count > 0 ? [.. options.Items.Distinct()] : RegistrySearch.Registries(names);
        var query = new SearchQuery(options.Query, options.Type?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            Number("--limit", options.Limit, 100), Number("--offset", options.Offset, 0));
        var results = RegistrySearch.Search(registries, query, names, skipFailures: options.Items.Count == 0);
        if (options.Json)
        {
            Console.WriteLine(Terminal.Json(SearchJson(results).ToJsonString(RegistryJson)));
            return 0;
        }

        foreach (var (registry, message) in results.Skipped)
        {
            Console.WriteLine($"Skipped {registry}: {message}");
        }
        var matching = $"{(string.IsNullOrWhiteSpace(query.Text) ? "" : $" matching \"{Terminal.Clean(query.Text)}\"")} in {string.Join(", ", registries)}";
        if (results.Items.Count == 0)
        {
            Console.WriteLine(results.Total == 0 ? $"No items{matching}." : $"{Count(results.Total, "item")}{matching}, and none after {results.Offset}.");
            return 0;
        }
        Console.WriteLine($"{Count(results.Total, "item")}{matching}:\n");
        var width = Math.Min(results.Items.Max(item => item.Address.Length), 60);
        foreach (var item in results.Items)
        {
            var type = Terminal.Clean(RegistrySearch.ShortType(item.Type ?? ""));
            Console.WriteLine($"  {Terminal.Clean(item.Address).PadRight(width)}  {type,-9}  {Shorten(item.Description ?? item.Title ?? "")}".TrimEnd());
        }
        if (results.HasMore)
        {
            Console.WriteLine($"\nThat's {results.Offset + 1}-{results.Offset + results.Items.Count}. For the next: --offset {results.Offset + results.Items.Count}");
        }
        Console.WriteLine($"\nRead one before you add it: {Dnx.Command($"view {Terminal.Clean(results.Items[0].Address)}")}");
        return 0;
    }

    private static int Number(string option, string? text, int otherwise)
    {
        if (text is null)
        {
            return otherwise;
        }
        return int.TryParse(text, out var number) ? number : throw new CliException($"'{option}' needs a number, not '{Terminal.Clean(text)}'");
    }

    private static string Shorten(string text)
    {
        var line = string.Join(' ', Terminal.Clean(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= DescriptionLength ? line : line[..(DescriptionLength - 3)].TrimEnd() + "...";
    }

    // The fields of shadcn's search --json.
    private static JsonObject SearchJson(SearchResults results)
    {
        var json = new JsonObject
        {
            ["pagination"] = new JsonObject { ["total"] = results.Total, ["offset"] = results.Offset, ["limit"] = results.Limit, ["hasMore"] = results.HasMore },
            ["items"] = new JsonArray([.. results.Items.Select(ItemJson)]),
        };
        if (results.Skipped.Count > 0)
        {
            json["errors"] = new JsonArray([.. results.Skipped.Select(skipped => new JsonObject { ["registry"] = skipped.Registry, ["message"] = skipped.Message })]);
        }
        return json;
    }

    private static JsonObject ItemJson(FoundItem item)
    {
        var json = new JsonObject();
        foreach (var (key, value) in new[] { ("name", item.Name), ("title", item.Title), ("type", item.Type), ("description", item.Description), ("registry", item.Registry), ("addCommandArgument", item.Address) })
        {
            if (value is not null)
            {
                json[key] = value;
            }
        }
        return json;
    }

    /// <summary>shadcn's view: the items' JSON, with their files' contents, to read before adding them.</summary>
    public static int View(Options options, string version)
    {
        if (options.Items.Count == 0)
        {
            throw new CliException("say what to view, e.g. 'blazix view button' or 'blazix view @acme/date-field'");
        }
        Console.WriteLine(Terminal.Json(ViewItems(options, version).ToJsonString(RegistryJson)));
        return 0;
    }

    /// <summary>The items' JSON, Blazix's own as add would write them into the project. It prints nothing.</summary>
    public static JsonArray ViewItems(Options options, string version)
    {
        var config = FindConfig(options) is { } path ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : [];
        var headingFont = FindConfig(options) is not null && Theme.HasHeadingFont(Layout(ComponentsProject(options, quiet: true)).Styles);
        return new JsonArray([.. SharedPlan.Read(options.Items, Directory.GetCurrentDirectory(), NamedRegistries(options), name => BuiltInJson(name, config, headingFont, version))]);
    }

    /// <summary>One of Blazix's items in the format of the others, in the project's namespace, style and icons.</summary>
    private static JsonObject BuiltInJson(string name, JsonObject config, bool headingFont, string version)
    {
        // The last one is the item, after what it depends on.
        var item = Registry.Resolve([name])[^1];
        var ns = (string?)config["namespace"] ?? "MyApp.Components.UI";
        var iconLibrary = Icons.Library((string?)config["iconLibrary"]);
        var usesIcons = false;
        var files = new JsonArray();
        foreach (var file in item.Files)
        {
            var content = Render(file, ns, Styles.Pick((string?)config["style"]), Styles.PickMenuColor((string?)config["menuColor"]), iconLibrary,
                (bool?)config["rtl"] ?? false, headingFont, out var fileUsesIcons);
            usesIcons |= fileUsesIcons;
            files.Add(new JsonObject { ["path"] = file, ["type"] = FileType(item, file), ["content"] = content });
        }
        var packages = new List<string>();
        if (item.UsesPrimitives)
        {
            packages.Add($"Blazix.Primitives@{version}");
        }
        if (usesIcons)
        {
            packages.Add($"{Icons.Package(iconLibrary)}@{version}");
        }
        packages.AddRange(item.Packages.Select(package => Registry.Package(package, version)).Select(package => $"{package.Id}@{package.Version}"));
        return new JsonObject
        {
            ["$schema"] = SharedItem.ItemSchema,
            ["name"] = item.Name,
            ["type"] = item.Type,
            ["description"] = item.Description,
            ["namespace"] = ns,
            ["dependencies"] = Texts(packages),
            ["registryDependencies"] = Texts(item.Dependencies),
            ["services"] = Texts(item.Services),
            ["files"] = files,
        };
    }

    private static string FileType(RegistryItem item, string file)
    {
        if (!item.IsBlock)
        {
            return item.Type;
        }
        return file == item.Page ? "registry:page" : "registry:component";
    }

    private static JsonArray Texts(IEnumerable<string> values) => new([.. values.Select(value => (JsonNode)value)]);
}
