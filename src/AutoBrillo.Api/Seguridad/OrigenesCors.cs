namespace AutoBrillo.Api.Seguridad;

/// <summary>
/// Interpreta WEB_ORIGIN: un origen, o varios separados por coma o punto y coma.
/// </summary>
public static class OrigenesCors
{
    public static string[] Parsear(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return [];

        return valor.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
