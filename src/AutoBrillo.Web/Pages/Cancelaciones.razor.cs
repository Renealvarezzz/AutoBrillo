using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Vista unificada de anulaciones. Solo el Administrador.</summary>
public partial class Cancelaciones
{
    private List<AnulacionDto> anulaciones = [];
    private DateTime? desde;
    private DateTime? hasta;
    private string tipo = "";

    protected override async Task CargarAsync() => await Consultar();

    private async Task Consultar()
    {
        var parametros = new List<string>();
        if (desde is not null) parametros.Add($"desde={desde:yyyy-MM-dd}");
        if (hasta is not null) parametros.Add($"hasta={hasta:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(tipo)) parametros.Add($"tipo={Uri.EscapeDataString(tipo)}");
        var url = parametros.Count == 0 ? "api/cancelaciones" : "api/cancelaciones?" + string.Join("&", parametros);
        anulaciones = await Operaciones.ObtenerAsync<List<AnulacionDto>>(url) ?? [];
    }
}
