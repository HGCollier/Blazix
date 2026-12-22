using Blazix.Cli.Registries;

namespace Blazix.Cli.Tests;

public sealed class AddressTests
{
    [Theory]
    [InlineData("button", "BuiltIn", "button")]
    [InlineData("acme/ui/date-field", "GitHub", "acme/ui/date-field")]
    [InlineData("acme/ui/forms/date-field#v1.0.0", "GitHub", "acme/ui/forms/date-field#v1.0.0")]
    [InlineData("acme/ui/date-field#feature/x", "GitHub", "acme/ui/date-field#feature/x")]
    [InlineData("https://acme.com/r/date-field.json", "Url", "https://acme.com/r/date-field.json")]
    [InlineData("http://localhost:5000/r/date-field.json", "Url", "http://localhost:5000/r/date-field.json")]
    [InlineData("./date-field.json", "LocalFile", "./date-field.json")]
    public void Reads_each_kind(string text, string kind, string shown)
    {
        var address = ItemAddress.Parse(text);
        Assert.Equal(kind, address.GetType().Name);
        Assert.Equal(shown, address.ToString());
    }

    [Fact]
    public void Leaves_secrets_out_of_a_url() =>
        Assert.Equal("https://acme.com/r/x.json", ItemAddress.Parse("https://me:secret@acme.com/r/x.json?token=secret").ToString());

    [Theory]
    [InlineData("http://acme.com/r/x.json")]
    [InlineData("file:///etc/passwd")]
    [InlineData("@acme/date-field")]
    [InlineData("acme/ui/x#")]
    [InlineData("acme/ui/x#-delete")]
    [InlineData("acme/ui/x#a..b")]
    [InlineData("acme/ui/x#a b")]
    public void Refuses(string text) => Assert.Throws<CliException>(() => ItemAddress.Parse(text));
}
