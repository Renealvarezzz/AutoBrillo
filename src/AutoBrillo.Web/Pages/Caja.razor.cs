using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Abrir, mover y cerrar la caja. Solo administrador y caja.</summary>
public partial class Caja
{
    private EstadoCajaDto? estado;
    private CajaAbiertaDto? abierta;
    private List<CajaCerradaDto> cerradas = [];
    private decimal montoInicial;
    private decimal importe;
    private string tipo = "Ingreso";
    private string medio = "Efectivo";
    private string concepto = "";
    private CajaCerradaDto? detalle;

    protected override string[] RolesPermitidos => [RolesPantalla.Administrador, RolesPantalla.Caja];

    protected override async Task CargarAsync()
    {
        estado = await Operaciones.ObtenerAsync<EstadoCajaDto>("api/caja");
        abierta = estado?.Abierta;
        cerradas = estado?.Cerradas ?? [];
        if (detalle is not null)
            detalle = cerradas.FirstOrDefault(x => x.Id_Cajas == detalle.Id_Cajas);
    }

    private void VerDetalle(CajaCerradaDto caja) => detalle = caja;

    private async Task Abrir()
    {
        if (montoInicial < 0) { await Alertas.MostrarErrorGeneralAsync("Revisá el monto", "El monto inicial no puede ser negativo."); return; }
        if (await HuboErrorAsync("No se pudo abrir la caja", await Operaciones.PostAsync("api/caja/abrir", new { montoInicial }))) return;
        montoInicial = 0;
        await CargarAsync();
    }

    private async Task RegistrarMovimiento()
    {
        if (importe <= 0 || string.IsNullOrWhiteSpace(concepto))
        {
            await Alertas.MostrarErrorGeneralAsync("Revisá el movimiento", "Indicá un importe mayor a cero y el concepto.");
            return;
        }

        if (await HuboErrorAsync("No se pudo registrar el movimiento", await Operaciones.PostAsync("api/caja/movimientos", new { tipo, concepto, importe, medioPago = medio }))) return;
        importe = 0;
        concepto = "";
        await CargarAsync();
    }

    private async Task Cerrar()
    {
        if (await HuboErrorAsync("No se pudo cerrar la caja", await Operaciones.PostAsync("api/caja/cerrar", new { }))) return;
        await CargarAsync();
    }

    private async Task Anular(MovimientoCajaDto movimiento)
    {
        var motivo = await PedirMotivoAsync($"el movimiento «{movimiento.Concepto}»");
        if (string.IsNullOrWhiteSpace(motivo)) return;
        if (await HuboErrorAsync("No se pudo anular", await Operaciones.PostAsync($"api/caja/movimientos/{movimiento.Id_Cajas_Movimientos}/anular", new { motivo }))) return;
        await CargarAsync();
    }

    private static string TextoEstado(MovimientoCajaDto movimiento) =>
        movimiento.Estado == "Anulado"
            ? $"Anulado por {movimiento.UsuarioAnulacion}: {movimiento.MotivoAnulacion}"
            : "Vigente";
}
