using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Reporte de stock para Administrador, Supervisor y Stock.</summary>
public partial class ReporteStock
{
    private List<ProductoDto> productos = [];
    private List<LineaStockDto> lineas = [];
    private List<FaltanteReporteDto> faltantes = [];
    private DateTime? desde;
    private DateTime? hasta;
    private int idProducto;

    protected override string[] RolesPermitidos => [RolesPantalla.Administrador, RolesPantalla.Supervisor, RolesPantalla.Stock];

    protected override async Task CargarAsync()
    {
        productos = (await Gestion.ObtenerProductosAsync() ?? [])
            .Where(p => p.Tipos.Count == 0 || p.Tipos.Any(t => t is not ("Servicio" or "Adicional")))
            .OrderBy(p => p.Descripcion)
            .ToList();
        await Consultar();
    }

    private async Task Consultar()
    {
        var url = "api/reportes/stock" + Consulta();
        var reporte = await Operaciones.ObtenerAsync<ReporteStockDto>(url);
        lineas = reporte?.Productos ?? [];
        faltantes = reporte?.Faltantes ?? [];
    }

    private string Consulta()
    {
        var parametros = new List<string>();
        if (desde is not null) parametros.Add($"desde={desde:yyyy-MM-dd}");
        if (hasta is not null) parametros.Add($"hasta={hasta:yyyy-MM-dd}");
        if (idProducto > 0) parametros.Add($"idProducto={idProducto}");
        return parametros.Count == 0 ? "" : "?" + string.Join("&", parametros);
    }
}
