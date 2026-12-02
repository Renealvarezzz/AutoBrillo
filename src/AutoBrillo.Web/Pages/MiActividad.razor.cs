using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>El funcionario consulta solo lo suyo. La persona la resuelve la API.</summary>
public partial class MiActividad
{
    private bool vinculado;
    private string? mensajeVinculo;
    private decimal total;
    private DateTime? desde;
    private DateTime? hasta;
    private List<MiLavadoDto> lavados = [];
    private List<MiComisionDto> comisiones = [];

    protected override string[] RolesPermitidos => [RolesPantalla.Funcionario];

    protected override Task CargarAsync() => CargarAsync(filtrar: false);

    private async Task Filtrar() => await CargarAsync(filtrar: true);

    private async Task LimpiarFiltro()
    {
        desde = null;
        hasta = null;
        await CargarAsync(filtrar: false);
    }

    private async Task CargarAsync(bool filtrar)
    {
        var url = "api/mi-actividad";
        if (filtrar && (desde is not null || hasta is not null))
        {
            var partes = new List<string>();
            if (desde is not null) partes.Add($"desde={desde:yyyy-MM-dd}");
            if (hasta is not null) partes.Add($"hasta={hasta:yyyy-MM-dd}");
            url += "?" + string.Join('&', partes);
        }

        var datos = await Operaciones.ObtenerAsync<MiActividadDto>(url);
        if (datos is null)
        {
            vinculado = false;
            mensajeVinculo = "No se pudo consultar tu actividad.";
            lavados = [];
            comisiones = [];
            total = 0;
            return;
        }

        vinculado = datos.Vinculado;
        mensajeVinculo = datos.Mensaje;
        lavados = datos.Lavados;
        comisiones = datos.Comisiones;
        total = datos.Total;
    }
}
