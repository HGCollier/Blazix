namespace Blazix.Registry;

/// <summary>
/// The look of a navigation menu trigger, e.g. for a
/// NavigationMenuLink that sits beside the triggers. Keep class names as complete string literals.
/// </summary>
public static class NavigationMenuTriggerStyle
{
    public const string Classes =
        "cn-navigation-menu-trigger group/navigation-menu-trigger inline-flex h-9 w-max items-center justify-center " +
        "outline-none disabled:pointer-events-none";

    public static string Get(string? @class = null) => ClassNames.Cn(Classes, @class);
}
