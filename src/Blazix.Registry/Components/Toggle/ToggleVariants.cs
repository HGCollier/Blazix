namespace Blazix.Registry;

public enum ToggleVariant
{
    Default,
    Outline,
}

public enum ToggleSize
{
    Default,
    Sm,
    Lg,
}

/// <summary>
/// The class recipe for Toggle and ToggleGroupItem.
/// Keep class names as complete string literals: Tailwind finds them by scanning source files.
/// </summary>
public static class ToggleVariants
{
    private const string Base =
        "cn-toggle group/toggle inline-flex items-center justify-center whitespace-nowrap outline-none " +
        "hover:bg-muted focus-visible:ring-[3px] disabled:pointer-events-none disabled:opacity-50 " +
        "[&_svg]:pointer-events-none [&_svg]:shrink-0";

    public static string Get(ToggleVariant variant = ToggleVariant.Default, ToggleSize size = ToggleSize.Default, string? @class = null) =>
        ClassNames.Cn(
            Base,
            variant switch
            {
                ToggleVariant.Outline => "cn-toggle-variant-outline",
                _ => "cn-toggle-variant-default",
            },
            size switch
            {
                ToggleSize.Sm => "cn-toggle-size-sm",
                ToggleSize.Lg => "cn-toggle-size-lg",
                _ => "cn-toggle-size-default",
            },
            @class);

    internal static string Name(ToggleVariant variant) => variant == ToggleVariant.Outline ? "outline" : "default";

    internal static string Name(ToggleSize size) => size switch
    {
        ToggleSize.Sm => "sm",
        ToggleSize.Lg => "lg",
        _ => "default",
    };
}
