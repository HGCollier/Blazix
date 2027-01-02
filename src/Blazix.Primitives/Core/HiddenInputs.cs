using Microsoft.AspNetCore.Components.Rendering;

namespace Blazix.Primitives;

/// <summary>The inputs that carry a select's or combobox's value for forms and the field's validation (required).</summary>
internal static class HiddenInputs
{
    public static void Add(RenderTreeBuilder builder, string id, string? name, IReadOnlyList<string> values, bool multiple, bool required, bool disabled)
    {
        builder.OpenElement(10, "input");
        builder.AddAttribute(11, "id", id);
        builder.AddAttribute(12, "name", multiple ? null : name);
        builder.AddAttribute(13, "value", multiple ? string.Join(',', values) : values.FirstOrDefault() ?? "");
        builder.AddAttribute(14, "required", required);
        builder.AddAttribute(15, "disabled", disabled);
        builder.AddAttribute(16, "tabindex", "-1");
        builder.AddAttribute(17, "aria-hidden", "true");
        builder.AddAttribute(18, "style", Js.VisuallyHidden);
        builder.CloseElement();
        if (multiple && name is not null)
        {
            foreach (var value in values)
            {
                builder.OpenElement(20, "input");
                builder.SetKey(value);
                builder.AddAttribute(21, "type", "hidden");
                builder.AddAttribute(22, "name", name);
                builder.AddAttribute(23, "value", value);
                builder.AddAttribute(24, "disabled", disabled);
                builder.CloseElement();
            }
        }
    }
}
