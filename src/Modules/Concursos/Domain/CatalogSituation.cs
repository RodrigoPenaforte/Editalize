namespace Editalize.Modules.Concursos.Domain;

public static class CatalogSituation
{
    public const string Open = "Open";
    public const string Closed = "Closed";
    public const string Expected = "Expected";
    public const string Unknown = "Unknown";

    public static string? Hint(string? status)
    {
        var folded = CatalogText.Fold(status);
        if (folded.Contains("previst", StringComparison.Ordinal))
        {
            return Expected;
        }

        if (folded.Contains("abert", StringComparison.Ordinal))
        {
            return Open;
        }

        if (folded.Contains("encerr", StringComparison.Ordinal))
        {
            return Closed;
        }

        return null;
    }

    public static string Resolve(DateOnly? start, DateOnly? end, string? hint, DateOnly today)
    {
        if (end is not null && start is not null && today >= start && today <= end)
        {
            return Open;
        }

        if (end is not null && start is null && today <= end)
        {
            return Open;
        }

        if (end is not null && today > end)
        {
            return Closed;
        }

        if (start is not null && today < start)
        {
            return Expected;
        }

        return hint is Open or Closed or Expected ? hint : Unknown;
    }

    public static string Label(string situation)
    {
        return situation switch
        {
            Open => "Inscrições abertas",
            Closed => "Inscrições encerradas",
            Expected => "Previsto",
            _ => "Não informado"
        };
    }
}
