using System.Diagnostics;
using Blazix.Cli.Registries;

namespace Blazix.Cli.Tests;

public sealed class SafePathTests : CliTest
{
    [Theory]
    [InlineData("DateField/DateField.razor")]
    [InlineData(".editorconfig")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("app/[...slug].razor")]
    public void Allows(string path) => Assert.Null(SafePath.Problem(path));

    [Theory]
    [InlineData("")]
    [InlineData("folder/")]
    [InlineData("../x.cs")]
    [InlineData("a/../../x.cs")]
    [InlineData("a/.../x.cs")]
    [InlineData("a/.. /x.cs")]
    [InlineData("..\\x.cs")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/x.cs")]
    [InlineData("C:x.cs")]
    [InlineData("x.cs:stream")]
    [InlineData("a//x.cs")]
    [InlineData("x\0.cs")]
    [InlineData(".git/hooks/pre-commit")]
    [InlineData("a/.GIT/config")]
    [InlineData("obj/x.targets")]
    [InlineData("NUL.txt")]
    [InlineData("a/con")]
    public void Refuses(string path) => Assert.NotNull(SafePath.Problem(path));

    [Fact]
    public void Refuses_a_link_that_leaves_the_project()
    {
        var outside = Directory.CreateTempSubdirectory("blazix-outside-").FullName;
        var project = Directory.CreateDirectory(Path.Combine(Root, "app")).FullName;
        try
        {
            Link(Path.Combine(project, "Components"), outside);
            Assert.Throws<CliException>(() => SafePath.Resolve(project, "Components/X.razor"));
        }
        finally
        {
            // The link itself, first: deleting the project's folder can't.
            Directory.Delete(Path.Combine(project, "Components"));
            Directory.Delete(outside, recursive: true);
        }
    }

    /// <summary>A junction on Windows, where a symbolic link needs an administrator.</summary>
    private static void Link(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true })!;
        process.WaitForExit();
        Assert.True(Directory.Exists(link));
    }

    [Fact]
    public void Resolves_inside_the_project() =>
        Assert.Equal(Path.Combine(Root, "a", "b.cs"), SafePath.Resolve(Root, "a/b.cs"));
}
