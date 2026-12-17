using System.Globalization;
using System.Text;

namespace Editalize.Modules.Concursos.Domain;

public static class CatalogText
{
    public static string Fold(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return string.Join(' ', builder.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public static string Clip(string value, int max)
    {
        return value.Length <= max ? value : value[..max];
    }

    public static string? ClipOptional(string? value, int max)
    {
        var clean = Clean(value);
        return clean is null ? null : Clip(clean, max);
    }

    public static string MatchKey(string institution, int? year, string? uf, string? board, string? city)
    {
        return string.Join('|', Fold(institution), year?.ToString(CultureInfo.InvariantCulture) ?? "", Fold(uf), Fold(board), Fold(city));
    }

    public static bool NoticesCompatible(string? left, string? right)
    {
        var first = Fold(left);
        var second = Fold(right);
        return first.Length == 0 || second.Length == 0 || first == second;
    }

    public static string? Education(string? value)
    {
        var clean = Clean(value);
        if (clean is null)
        {
            return null;
        }

        var parts = clean.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var labels = parts.Select(Label).Where(item => item.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return labels.Length == 0 ? null : string.Join(", ", labels);
    }

    private static string Label(string token)
    {
        return Fold(token) switch
        {
            "fundamental" => "Fundamental",
            "medio" => "Médio",
            "tecnico" => "Técnico",
            "superior" => "Superior",
            _ => Clean(token) ?? ""
        };
    }
}
