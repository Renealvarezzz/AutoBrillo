using AutoBrillo.Api.Seguridad;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>Anulaciones de compras, ventas, lavados y movimientos manuales de caja. Solo el Administrador.</summary>
[ApiController, Authorize(Roles = RolesAutoBrillo.Administrador), Route("api/cancelaciones")]
public class CancelacionesController(IRepositorioSprintTres repo) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] string? tipo, CancellationToken ct)
    {
        var lista = await repo.ObtenerAnulacionesAsync(desde, hasta, tipo, ct);
        return Ok(lista.Select(a => new { a.Tipo, a.Referencia, a.Fecha, a.Usuario, a.Motivo }));
    }
}
