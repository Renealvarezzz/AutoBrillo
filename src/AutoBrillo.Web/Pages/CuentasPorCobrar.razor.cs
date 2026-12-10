using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Deuda por cliente y pagos parciales. Supervisor consulta; Administrador y Caja cobran.</summary>
public partial class CuentasPorCobrar
{
    private List<ClienteCreditoDto> opciones = [];
    private List<ClienteCreditoDto> clientes = [];
    private List<VentaCreditoDto> ventas = [];
    private int idCliente;
    private bool soloConSaldo;
    private bool puedePagar;
    private int idPago;
    private decimal importe;
    private string medio = "Efectivo";

    protected override async Task CargarAsync() => await Consultar();

    private async Task Consultar()
    {
        puedePagar = await Autenticacion.TieneAlgunRolAsync(RolesPantalla.Administrador, RolesPantalla.Caja);
        var consulta = "api/cuentas-por-cobrar";
        var parametros = new List<string>();
        if (idCliente > 0) parametros.Add($"idPersona={idCliente}");
        if (soloConSaldo) parametros.Add("conSaldo=true");
        if (parametros.Count > 0) consulta += "?" + string.Join("&", parametros);
        var todos = await Operaciones.ObtenerAsync<CuentasPorCobrarDto>("api/cuentas-por-cobrar");
        opciones = todos?.Clientes ?? [];
        var datos = parametros.Count == 0 ? todos : await Operaciones.ObtenerAsync<CuentasPorCobrarDto>(consulta);
        clientes = datos?.Clientes ?? [];
        ventas = datos?.Ventas ?? [];
        if (idCliente > 0 && clientes.All(c => c.Id_Personas != idCliente))
            idCliente = 0;
    }

    private void ElegirPago(VentaCreditoDto venta)
    {
        idPago = venta.Id_Ventas;
        importe = venta.Saldo;
        medio = "Efectivo";
    }

    private void CancelarPago() => idPago = 0;

    private async Task ConfirmarPago()
    {
        if (importe <= 0)
        {
            await Alertas.MostrarErrorGeneralAsync("Revisá el importe", "Ingresá un importe de pago válido.");
            return;
        }

        if (await HuboErrorAsync("No se pudo registrar el pago", await Operaciones.PostAsync($"api/cuentas-por-cobrar/{idPago}/pagos", new { medioPago = medio, importe }))) return;
        idPago = 0;
        importe = 0;
        await Consultar();
    }

    private static string TextoLimite(decimal? limite) => limite is > 0 ? FormatoGuaranies.Gs(limite.Value) : "Sin crédito";
}
