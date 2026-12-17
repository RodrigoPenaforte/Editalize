namespace Editalize.Modules.Concursos.Domain;

public static class BrazilianRegion
{
    public const string North = "Norte";
    public const string Northeast = "Nordeste";
    public const string CentralWest = "Centro-Oeste";
    public const string Southeast = "Sudeste";
    public const string South = "Sul";

    private static readonly Dictionary<string, string> ByState = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AC"] = North, ["AM"] = North, ["AP"] = North, ["PA"] = North, ["RO"] = North, ["RR"] = North, ["TO"] = North,
        ["AL"] = Northeast, ["BA"] = Northeast, ["CE"] = Northeast, ["MA"] = Northeast, ["PB"] = Northeast,
        ["PE"] = Northeast, ["PI"] = Northeast, ["RN"] = Northeast, ["SE"] = Northeast,
        ["DF"] = CentralWest, ["GO"] = CentralWest, ["MS"] = CentralWest, ["MT"] = CentralWest,
        ["ES"] = Southeast, ["MG"] = Southeast, ["RJ"] = Southeast, ["SP"] = Southeast,
        ["PR"] = South, ["RS"] = South, ["SC"] = South
    };

    public static string? FromState(string? uf)
    {
        var code = CatalogText.Clean(uf)?.ToUpperInvariant();
        return code is not null && ByState.TryGetValue(code, out var region) ? region : null;
    }

    public static bool Known(string? region)
    {
        return region is North or Northeast or CentralWest or Southeast or South;
    }
}
