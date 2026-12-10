using AutoBrillo.Api.Contratos;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>Agenda de reservas. Funcionario y Stock no entran.</summary>
[ApiController, Authorize(Roles = RolesAutoBrillo.Reservas), Route("api/reservas")]
public class ReservasController(IRepositorioSprintTres repo) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener([FromQuery] DateTime? fecha, [FromQuery] string? estado, CancellationToken ct)
    {
        var agenda = await repo.ObtenerReservasAsync(fecha, estado, ct);
        return Ok(new
        {
            ahora = agenda.Ahora,
            reservas = agenda.Reservas.Select(x => new
            {
                x.Reserva.Id_Reservas,
                x.Reserva.Id_Personas,
                Cliente = x.Reserva.Cliente?.Nombre ?? "",
                x.Reserva.Id_Vehiculos,
                Vehiculo = x.Reserva.Vehiculo?.Patente ?? "",
                x.Reserva.Sector,
                x.Reserva.Id_Fosas,
                Fosa = x.Reserva.Fosa?.Nombre ?? "",
                x.Reserva.Fecha,
                x.Reserva.Estado,
                x.Id_Lavados
            })
        });
    }

    [HttpPost]
    public async Task<IActionResult> Registrar(ReservaRequest r, CancellationToken ct)
    {
        var reserva = new Reserva { Id_Personas = r.Id_Personas, Id_Vehiculos = r.Id_Vehiculos, Sector = r.Sector, Id_Fosas = r.Id_Fosas ?? 0, Fecha = r.Fecha };
        await repo.RegistrarReservaAsync(reserva, User.IdUsuario(), ct);
        return Ok(new { reserva.Id_Reservas, reserva.Estado });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Editar(int id, ReservaRequest r, CancellationToken ct)
    {
        var entrada = new Reserva { Id_Personas = r.Id_Personas, Id_Vehiculos = r.Id_Vehiculos, Sector = r.Sector, Id_Fosas = r.Id_Fosas ?? 0, Fecha = r.Fecha };
        await repo.ActualizarReservaAsync(id, entrada, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/atender")]
    public async Task<IActionResult> Atender(int id, CancellationToken ct)
    {
        var reserva = await repo.MarcarReservaAtendidaAsync(id, ct);
        return Ok(new { reserva.Id_Reservas, reserva.Estado, reserva.FechaAtencion });
    }
}
