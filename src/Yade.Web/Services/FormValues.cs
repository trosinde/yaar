using Yade.Web.Data;

namespace Yade.Web.Services;

/// <summary>Values of a posted form that are not part of the form model: one select per project or per member.</summary>
public static class FormValues
{
    /// <summary>The raw value of a field of the posted form, or empty.</summary>
    public static string Get(HttpContext? context, string name)
    {
        if (context is null || !context.Request.HasFormContentType)
        {
            return "";
        }

        return context.Request.Form[name].ToString();
    }

    /// <summary>Every value of a field of the posted form, e.g. ticked checkboxes with the same name.</summary>
    public static IReadOnlyList<string> All(HttpContext? context, string name)
    {
        if (context is null || !context.Request.HasFormContentType)
        {
            return [];
        }

        return [.. context.Request.Form[name].Where(v => v is not null).Select(v => v!)];
    }

    /// <summary>The role chosen in the select <c>role-&lt;id&gt;</c>, or null for none.</summary>
    public static ProjectRole? Role(HttpContext? context, object id) =>
        Parse(Get(context, $"role-{id}"));

    public static ProjectRole? Parse(string? value) =>
        value is { Length: > 0 } && char.IsLetter(value[0]) && Enum.TryParse<ProjectRole>(value, out var role) && Enum.IsDefined(role) ? role : null;
}
