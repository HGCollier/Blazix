namespace Blazix.Registry;

/// <summary>
/// The class recipe for a sidebar menu button.
/// Keep class names as complete string literals: Tailwind finds them by scanning source files.
/// </summary>
public static class SidebarMenuButtonVariants
{
    private const string Base =
        "cn-sidebar-menu-button peer/menu-button group/menu-button flex w-full items-center overflow-hidden " +
        "outline-hidden disabled:pointer-events-none disabled:opacity-50 aria-disabled:pointer-events-none " +
        "aria-disabled:opacity-50 [&_svg]:size-4 [&_svg]:shrink-0 [&>span:last-child]:truncate";

    public static string Get(SidebarMenuButtonVariant variant = SidebarMenuButtonVariant.Default,
        SidebarMenuButtonSize size = SidebarMenuButtonSize.Default, string? @class = null) =>
        ClassNames.Cn(
            Base,
            variant == SidebarMenuButtonVariant.Outline
                ? "cn-sidebar-menu-button-variant-outline"
                : "cn-sidebar-menu-button-variant-default",
            size switch
            {
                SidebarMenuButtonSize.Sm => "cn-sidebar-menu-button-size-sm",
                SidebarMenuButtonSize.Lg => "cn-sidebar-menu-button-size-lg",
                _ => "cn-sidebar-menu-button-size-default",
            },
            @class);
}
