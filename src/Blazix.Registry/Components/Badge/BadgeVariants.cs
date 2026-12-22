namespace Blazix.Registry;

/// <summary>
/// The class recipe for anything that should look like a badge.
/// Keep class names as complete string literals: Tailwind finds them by scanning source files.
/// </summary>
public static class BadgeVariants
{
    private const string Base =
        "cn-badge group/badge inline-flex w-fit shrink-0 items-center justify-center overflow-hidden " +
        "whitespace-nowrap focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 " +
        "aria-invalid:border-destructive aria-invalid:ring-destructive/20 dark:aria-invalid:ring-destructive/40 " +
        "[&>svg]:pointer-events-none";

    public static string Get(BadgeVariant variant = BadgeVariant.Default, string? @class = null) =>
        ClassNames.Cn(
            Base,
            variant switch
            {
                BadgeVariant.Secondary => "cn-badge-variant-secondary",
                BadgeVariant.Destructive => "cn-badge-variant-destructive",
                BadgeVariant.Outline => "cn-badge-variant-outline",
                BadgeVariant.Ghost => "cn-badge-variant-ghost",
                BadgeVariant.Link => "cn-badge-variant-link",
                _ => "cn-badge-variant-default",
            },
            @class);

    /// <summary>The value for <c>data-variant</c>.</summary>
    public static string Name(BadgeVariant variant) => variant switch
    {
        BadgeVariant.Secondary => "secondary",
        BadgeVariant.Destructive => "destructive",
        BadgeVariant.Outline => "outline",
        BadgeVariant.Ghost => "ghost",
        BadgeVariant.Link => "link",
        _ => "default",
    };
}
