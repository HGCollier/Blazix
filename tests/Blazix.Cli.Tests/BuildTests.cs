using Blazix.Cli.Registries;

namespace Blazix.Cli.Tests;

public sealed class BuildTests : CliTest
{
    private const string DateField = "@namespace Acme.Components.UI\n@inherits ComponentBase\n\n<input class=\"border <&>\" />\n";

    private void WriteRegistry(string items = """
        [{
          "name": "date-field",
          "type": "registry:ui",
          "description": "A date.",
          "dependencies": ["NodaTime@3.2.0"],
          "files": [{ "path": "DateField/DateField.razor", "type": "registry:ui" }]
        }]
        """)
    {
        Write("DateField/DateField.razor", DateField);
        Write("registry.json", $$"""
            { "name": "acme", "homepage": "https://acme.com", "namespace": "Acme.Components.UI", "items": {{items}} }
            """);
    }

    private static int Build(params string[] args) => Commands.Build(Options.Parse(args));

    private static int Validate(params string[] args) => Commands.ValidateRegistry(Options.Parse(args));

    [Fact]
    public void Writes_each_item_and_the_catalog()
    {
        WriteRegistry();
        Assert.Equal(0, Build("-o", "public/r"));

        var item = ReadJson("public/r/date-field.json");
        Assert.Equal(SharedItem.ItemSchema, (string?)item["$schema"]);
        Assert.Equal("Acme.Components.UI", (string?)item["namespace"]);
        Assert.Equal(DateField, (string?)item["files"]![0]!["content"]);
        // Read by people too.
        Assert.Contains("<input class=\\\"border <&>\\\" />", Read("public/r/date-field.json"));

        var catalog = ReadJson("public/r/registry.json");
        Assert.Equal("acme", (string?)catalog["name"]);
        Assert.Null(catalog["items"]![0]!["files"]![0]!["content"]);
        Assert.Equal("A date.", (string?)catalog["items"]![0]!["description"]);
    }

    [Fact]
    public void Flattens_includes_with_paths_from_the_root()
    {
        Write("registry.json", """{ "name": "acme", "homepage": "https://acme.com", "namespace": "Acme.UI", "include": ["forms/registry.json"] }""");
        Write("forms/registry.json", """{ "items": [{ "name": "a", "type": "registry:lib", "files": [{ "path": "A.cs", "type": "registry:lib" }] }] }""");
        Write("forms/A.cs", "namespace Acme.UI;\n");
        Assert.Equal(0, Build());

        Assert.Equal("forms/A.cs", (string?)ReadJson("wwwroot/r/a.json")["files"]![0]!["path"]);
        Assert.Equal("Acme.UI", (string?)ReadJson("wwwroot/r/a.json")["namespace"]);
        Assert.Null(ReadJson("wwwroot/r/registry.json")["include"]);
    }

    [Fact]
    public void Writes_nothing_for_a_broken_registry()
    {
        WriteRegistry("""[{ "name": "a", "type": "registry:ui", "files": [{ "path": "Missing.razor", "type": "registry:ui" }] }]""");
        Assert.Equal(1, Build());
        Assert.False(Directory.Exists(Path.Combine(Root, "wwwroot")));
        Assert.Contains("there's no file \"Missing.razor\"", Output);
    }

    [Fact]
    public void Validates()
    {
        WriteRegistry();
        Assert.Equal(0, Validate());
        Assert.Contains("The registry is valid: 1 item in 1 file.", Output);
    }

    [Fact]
    public void Reports_every_problem_at_once()
    {
        Write("registry.json", """
            {
              "name": "acme",
              "include": ["../other/registry.json", "ui"],
              "items": [
                { "name": "a", "type": "registry:hook" },
                { "name": "a", "type": "registry:ui", "dependencies": ["@radix-ui/react-slot"], "tailwind": {} },
                { "name": "../b", "type": "registry:ui" },
                { "name": "c", "type": "registry:file", "files": [{ "path": "C.md", "type": "registry:file" }] },
                { "name": "d", "type": "registry:file", "files": [{ "path": "C.md", "type": "registry:file", "target": "~/../C.md" }] },
                { "type": "registry:ui" }
              ]
            }
            """);
        Write("C.md", "c");
        Assert.Equal(1, Validate());
        foreach (var expected in new[]
        {
            "\"homepage\" is missing", "\"../other/registry.json\"", "\"ui\" isn't a registry.json", "Blazor has no hooks", "another item has this name",
            "\"@radix-ui/react-slot\" isn't a NuGet package", "Tailwind 3", "\"../b\" can't be a name", "needs a \"target\"", "its target \"~/../C.md\"", "\"name\" is missing",
        })
        {
            Assert.Contains(expected, Output);
        }
    }

    [Theory]
    [InlineData("\"Acme.Components.UI\"", "namespace Acme.Services;", "not Acme.Components.UI")]
    [InlineData("null", "namespace Acme.Services;", "doesn't say which is its own")]
    public void Reports_code_in_another_namespace(string ns, string code, string expected)
    {
        Write("registry.json", $$"""
            { "name": "acme", "homepage": "h", "namespace": {{ns}}, "items": [{ "name": "a", "type": "registry:lib", "files": [{ "path": "A.cs", "type": "registry:lib" }] }] }
            """);
        Write("A.cs", code);
        Assert.Equal(1, Validate());
        Assert.Contains(expected, Output);
    }

    [Fact]
    public void Reports_includes_in_a_circle()
    {
        Write("registry.json", """{ "name": "a", "homepage": "h", "include": ["x/registry.json", "x/registry.json"] }""");
        Write("x/registry.json", """{ "items": [] }""");
        Assert.Equal(1, Validate());
        Assert.Contains("included twice", Output);
    }

    [Theory]
    [InlineData("{ nope")]
    [InlineData("[]")]
    [InlineData("""{ "name": "a", "name": "b" }""")]
    public void Reports_bad_json(string json)
    {
        Write("registry.json", json);
        Assert.Equal(1, Validate());
        Assert.Contains("The registry has", Output);
    }
}
