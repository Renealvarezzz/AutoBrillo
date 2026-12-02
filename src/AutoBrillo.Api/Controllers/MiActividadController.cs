using AutoBrillo.Api.Contratos;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>
/// Lavados y comisiones de la persona vinculada al usuario autenticado.
/// El id de persona sale del claim, nunca de la ruta ni de la consulta.
/// </summary>
[ApiController, Authorize(Roles = RolesAutoBrillo.Funcionario), Route("api/mi-actividad")]
public class MiActividadController(IRepositorioSprintTres repo) : ControllerBase
{
    public const string MensajeSinPersona = "Tu usuario no está vinculado a una persona. Pedile a un administrador que lo asocie. Hasta entonces no se muestran lavados ni comisiones.";

    [HttpGet]
    public async Task<IActionResult> Obtener([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, CancellationToken ct)
    {
        var idPersona = User.IdPersona();
        if (idPersona is null)
            return Ok(new MiActividadResponse(false, MensajeSinPersona, 0, [], []));

        var actividad = await repo.ConsultarActividadPropiaAsync(idPersona.Value, desde, hasta, ct);
        return Ok(new MiActividadResponse(
            true,
            null,
            actividad.TotalNoAnuladas,
            actividad.Lavados.Select(x => new MiLavadoResponse(
                x.Fecha,
                x.Vehiculo?.Patente ?? "",
                string.Join(", ", x.Servicios.Select(s => s.Producto?.Descripcion).Where(s => !string.IsNullOrWhiteSpace(s))),
                x.Estado)).ToList(),
            actividad.Comisiones.Select(c => new MiComisionResponse(c.Id_Ventas, c.PorcentajeAplicado, c.Importe, c.Anulada)).ToList()));
    }
}
