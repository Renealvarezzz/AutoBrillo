using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Reporte de caja para Administrador y Caja.</summary>
public partial class ReporteCaja
{
    private List<CajaReporteDto> cajas = [];
    private List<MedioReporteDto> totales = [];
    private DateTime? desde;
    private DateTime? hasta;

    protected override string[] RolesPermitidos => [RolesPantalla.Administrador, RolesPantalla.Caja];

    protected override Task CargarAsync() => Consultar();

    private async Task Consultar()
    {
        var parametros = new List<string>();
        if (desde is not null) parametros.Add($"desde={desde:yyyy-MM-dd}");
        if (hasta is not null) parametros.Add($"hasta={hasta:yyyy-MM-dd}");
        var url = parametros.Count == 0 ? "api/reportes/caja" : "api/reportes/caja?" + string.Join("&", parametros);
        var reporte = await Operaciones.ObtenerAsync<ReporteCajaDto>(url);
        cajas = reporte?.Cajas ?? [];
        totales = reporte?.Totales ?? [];
    }

    private static string TextoMedios(IEnumerable<MedioReporteDto> medios, bool ingresos) =>
        string.Join(" · ", medios.Select(m => $"{m.Medio} {FormatoGuaranies.Gs(ingresos ? m.Ingresos : m.Egresos)}"));
}
