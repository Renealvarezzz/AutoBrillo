using AutoBrillo.Api.Contratos;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>
/// Deuda y crédito disponible. Supervisor consulta. Administrador y Caja registran pagos.
/// El límite se cambia en personas, solo el Administrador.
/// </summary>
[ApiController, Authorize(Roles = RolesAutoBrillo.CuentasPorCobrar), Route("api/cuentas-por-cobrar")]
public class CuentasPorCobrarController(IRepositorioSprintTres repo) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener([FromQuery] int? idPersona, [FromQuery] bool conSaldo, CancellationToken ct)
    {
        var estado = await repo.ObtenerCuentasPorCobrarAsync(idPersona, conSaldo, ct);
        return Ok(new
        {
            clientes = estado.Clientes.Select(c => new
            {
                c.Id_Personas,
                c.Nombre,
                c.Activo,
                c.LimiteCredito,
                c.Deuda,
                c.Disponible
            }),
            ventas = estado.Ventas.Select(v => new
            {
                v.Id_Ventas,
                v.Id_Personas,
                v.Cliente,
                v.Fecha,
                v.Total,
                v.Pagado,
                v.Saldo,
                v.Estado
            })
        });
    }

    [HttpPost("{idVenta:int}/pagos"), Authorize(Roles = RolesAutoBrillo.AdministracionCaja)]
    public async Task<IActionResult> Pagar(int idVenta, CobroRequest r, CancellationToken ct)
    {
        await repo.RegistrarPagoCuentaAsync(idVenta, r.MedioPago, r.Importe, User.IdUsuario(), ct);
        return NoContent();
    }
}
