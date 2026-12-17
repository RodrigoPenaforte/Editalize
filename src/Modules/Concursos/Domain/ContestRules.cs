namespace Editalize.Modules.Concursos.Domain;

public static class ContestRules
{
    public const int NameMaxLength = 160;
    public const int InstitutionMaxLength = 160;
    public const int BoardMaxLength = 120;
    public const int RoleMaxLength = 160;
    public const int RegionMaxLength = 80;
    public const int NotesMaxLength = 2000;
    public const int MinimumYear = 1980;

    public static bool TryNormalize(
        string? name,
        string? institution,
        string? board,
        string? role,
        string? region,
        int? year,
        DateOnly? examDate,
        string? notes,
        string? situation,
        int currentYear,
        out ContestDraft draft,
        out IReadOnlyDictionary<string, string[]> errors)
    {
        var result = new Dictionary<string, string[]>();
        var normalizedName = NormalizeRequired(name, "name", "Informe o nome do concurso.", NameMaxLength, "O nome pode ter no máximo 160 caracteres.", result);
        if (normalizedName is { Length: > 0 and < 2 })
        {
            result["name"] = ["O nome precisa ter pelo menos 2 caracteres."];
        }

        var normalizedInstitution = NormalizeOptional(institution, "institution", InstitutionMaxLength, "O órgão pode ter no máximo 160 caracteres.", result);
        var normalizedBoard = NormalizeOptional(board, "board", BoardMaxLength, "A banca pode ter no máximo 120 caracteres.", result);
        var normalizedRole = NormalizeOptional(role, "role", RoleMaxLength, "O cargo pode ter no máximo 160 caracteres.", result);
        var normalizedRegion = NormalizeOptional(region, "region", RegionMaxLength, "O estado ou a região pode ter no máximo 80 caracteres.", result);
        var normalizedNotes = NormalizeOptional(notes, "notes", NotesMaxLength, "As observações podem ter no máximo 2000 caracteres.", result);

        var maximumYear = currentYear + 5;
        if (year is int informedYear && (informedYear < MinimumYear || informedYear > maximumYear))
        {
            result["year"] = [$"O ano precisa estar entre {MinimumYear} e {maximumYear}."];
        }

        if (examDate is DateOnly date && (date.Year < MinimumYear || date.Year > currentYear + 10))
        {
            result["examDate"] = ["A data da prova está fora do intervalo aceito."];
        }

        var parsed = ContestSituation.Preparing;
        var situationName = situation?.Trim();
        if (string.IsNullOrEmpty(situationName)
            || !Enum.TryParse(situationName, ignoreCase: false, out parsed)
            || Enum.GetName(parsed) != situationName)
        {
            result["situation"] = ["Informe uma situação válida."];
        }

        if (result.Count > 0 || normalizedName is null)
        {
            draft = default;
            errors = result;
            return false;
        }

        draft = new ContestDraft(
            normalizedName,
            normalizedInstitution,
            normalizedBoard,
            normalizedRole,
            normalizedRegion,
            year,
            examDate,
            normalizedNotes,
            parsed);
        errors = result;
        return true;
    }

    private static string? NormalizeRequired(string? value, string key, string missing, int maxLength, string tooLong, Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            errors[key] = [missing];
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors[key] = [tooLong];
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, string key, int maxLength, string tooLong, Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors[key] = [tooLong];
        }

        return trimmed;
    }
}
