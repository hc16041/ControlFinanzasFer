namespace ControlFinanzas.Api.Application.Common;

public static class InputText
{
    public static string? NormalizeNote(string? note)
    {
        var text = note?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.Length > 500)
        {
            throw AppException.BadRequest("NOTE_TOO_LONG", "La nota no puede superar 500 caracteres.");
        }

        return text;
    }

    public static string RequireName(string? value, string fieldLabel = "nombre")
    {
        var name = value?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw AppException.BadRequest("INVALID_NAME", $"El {fieldLabel} es obligatorio.");
        }

        if (name.Length > 80)
        {
            throw AppException.BadRequest("INVALID_NAME", $"El {fieldLabel} no puede superar 80 caracteres.");
        }

        return name;
    }
}
