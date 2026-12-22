namespace Blazix.Cli;

/// <summary>
/// What a string of a component's classes becomes in a style: the classes its cn-* markers stand for merged in ahead of
/// its own, so its own win a conflict, without the markers. The CLI writes the result into the files it copies (Styles).
/// The menu markers follow shadcn's transform-menu: <c>cn-menu-target</c> becomes <c>dark</c> when the menus are
/// inverted, and <c>cn-menu-translucent</c>'s classes are merged in last when they're translucent.
/// </summary>
internal static class StyleMarkers
{
    /// <summary>The menu colors, as shadcn's create lists them; default is the default.</summary>
    public static readonly string[] MenuColors = ["default", "inverted", "default-translucent", "inverted-translucent"];

    private const string MenuTarget = "cn-menu-target";
    private const string MenuTranslucent = "cn-menu-translucent";

    // Markers shadcn's CLI drops unapplied: the logical sides of an RTL option Blazix does its own way.
    private const string LogicalSides = "cn-logical-sides";

    /// <param name="text">The string's classes, markers and all.</param>
    /// <param name="map">Each marker's classes in the style.</param>
    /// <param name="menuColor">One of <see cref="MenuColors"/>.</param>
    /// <param name="kept">Markers that stay for a later step.</param>
    /// <param name="cn">The registry's Cn, which merges class lists.</param>
    public static IEnumerable<string> Expand(string text, IReadOnlyDictionary<string, string> map, string menuColor, Func<string, bool> kept,
        Func<string?[], string> cn)
    {
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var styleClasses = tokens.Where(t => IsMarker(t) && !kept(t) && t is not (MenuTarget or MenuTranslucent or LogicalSides))
            .Select(map.GetValueOrDefault).OfType<string>();
        var inverted = menuColor is "inverted" or "inverted-translucent";
        var translucent = menuColor is "default-translucent" or "inverted-translucent";
        var own = string.Join(' ', tokens.Select(t => t == MenuTarget && inverted ? "dark" : t));
        var merged = cn([string.Join(' ', styleClasses), own]);
        if (translucent && tokens.Contains(MenuTranslucent) && map.TryGetValue(MenuTranslucent, out var translucentClasses))
        {
            merged = cn([merged, translucentClasses]);
        }
        return merged.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => !IsMarker(t) || kept(t));
    }

    /// <summary>Whether the token is a marker: a class that starts with cn-.</summary>
    private static bool IsMarker(string token) => token.StartsWith("cn-", StringComparison.Ordinal);
}
