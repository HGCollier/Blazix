namespace Blazix.Registry;

public enum ButtonVariant
{
    Default,
    Outline,
    Secondary,
    Ghost,
    Destructive,
    Link,
}

public enum ButtonSize
{
    Default,
    Xs,
    Sm,
    Lg,
    Icon,
    IconXs,
    IconSm,
    IconLg,
}

/// <summary>
/// The class recipe for anything that should look like a button.
/// Keep class names as complete string literals: Tailwind finds them by scanning source files.
/// </summary>
public static class ButtonVariants
{
    private const string Base =
        "cn-button group/button inline-flex shrink-0 items-center justify-center whitespace-nowrap transition-all " +
        "outline-none select-none disabled:pointer-events-none disabled:opacity-50 [&_svg]:pointer-events-none " +
        "[&_svg]:shrink-0";

    public static string Get(ButtonVariant variant = ButtonVariant.Default, ButtonSize size = ButtonSize.Default, string? @class = null) =>
        ClassNames.Cn(
            Base,
            variant switch
            {
                ButtonVariant.Outline => "cn-button-variant-outline",
                ButtonVariant.Secondary => "cn-button-variant-secondary",
                ButtonVariant.Ghost => "cn-button-variant-ghost",
                ButtonVariant.Destructive => "cn-button-variant-destructive",
                ButtonVariant.Link => "cn-button-variant-link",
                _ => "cn-button-variant-default",
            },
            size switch
            {
                ButtonSize.Xs => "cn-button-size-xs",
                ButtonSize.Sm => "cn-button-size-sm",
                ButtonSize.Lg => "cn-button-size-lg",
                ButtonSize.Icon => "cn-button-size-icon",
                ButtonSize.IconXs => "cn-button-size-icon-xs",
                ButtonSize.IconSm => "cn-button-size-icon-sm",
                ButtonSize.IconLg => "cn-button-size-icon-lg",
                _ => "cn-button-size-default",
            },
            @class);
}
