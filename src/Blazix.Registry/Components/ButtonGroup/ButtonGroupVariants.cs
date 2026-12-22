namespace Blazix.Registry;

/// <summary>
/// The class recipe for a group of buttons.
/// Keep class names as complete string literals: Tailwind finds them by scanning source files.
/// </summary>
public static class ButtonGroupVariants
{
    private const string Base =
        "cn-button-group flex w-fit items-stretch *:focus-visible:relative *:focus-visible:z-10 " +
        "[&>[data-slot=select-trigger]:not([class*='w-'])]:w-fit [&>input]:flex-1";

    public static string Get(Orientation orientation = Orientation.Horizontal, string? @class = null) =>
        ClassNames.Cn(
            Base,
            orientation == Orientation.Vertical
                ? "cn-button-group-orientation-vertical flex-col *:data-slot:rounded-b-none " +
                  "[&>[data-slot]~[data-slot]]:rounded-t-none [&>[data-slot]~[data-slot]]:border-t-0"
                : "cn-button-group-orientation-horizontal *:data-slot:rounded-r-none " +
                  "[&>[data-slot]~[data-slot]]:rounded-l-none [&>[data-slot]~[data-slot]]:border-l-0",
            @class);
}
