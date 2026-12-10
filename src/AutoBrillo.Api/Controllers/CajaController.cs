using AutoBrillo.Api.Contratos;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>Apertura, movimientos y cierre. Supervisor y el resto de los roles quedan afuera.</summary>
[ApiController, Authorize(Roles = RolesAutoBrillo.AdministracionCaja), Route("api/caja")]
public class CajaController(IRepositorioSprintTres repo) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener(CancellationToken ct)
    {
        var estado = await repo.ObtenerEstadoCajaAsync(ct);
        return Ok(new EstadoCajaResponse(estado.Abierta is null ? null : ConvertirAbierta(estado), estado.Cerradas.Select(ConvertirCerrada).ToList()));
    }

    [HttpPost("abrir")]
    public async Task<IActionResult> Abrir(AbrirCajaRequest r, CancellationToken ct)
    {
        var caja = await repo.AbrirCajaAsync(r.MontoInicial, User.IdUsuario(), ct);
        return Ok(new { caja.Id_Cajas, caja.FechaApertura });
    }

    [HttpPost("movimientos")]
    public async Task<IActionResult> Movimiento(MovimientoCajaRequest r, CancellationToken ct)
    {
        await repo.RegistrarMovimientoCajaAsync(r.Tipo, r.Concepto, r.Importe, r.MedioPago, User.IdUsuario(), ct);
        return NoContent();
    }

    [HttpPost("movimientos/{id:int}/anular"), Authorize(Roles = RolesAutoBrillo.Administrador)]
    public async Task<IActionResult> AnularMovimiento(int id, AnulacionRequest r, CancellationToken ct)
    {
        await repo.AnularMovimientoCajaAsync(id, r.Motivo ?? "", User.IdUsuario(), ct);
        return NoContent();
    }

    [HttpPost("cerrar")]
    public async Task<IActionResult> Cerrar(CancellationToken ct)
    {
        var caja = await repo.CerrarCajaAsync(User.IdUsuario(), ct);
        return Ok(new { caja.Id_Cajas, caja.SaldoCierre, caja.FechaCierre });
    }

    private static CajaAbiertaResponse ConvertirAbierta(EstadoCaja estado)
    {
        var caja = estado.Abierta!;
        return new CajaAbiertaResponse(
            caja.Id_Cajas,
            caja.MontoInicial,
            caja.FechaApertura,
            caja.UsuarioApertura?.Nombre ?? "",
            estado.Saldo,
            estado.SaldosPorMedio.Select(x => new SaldoMedioResponse(x.Medio, x.Saldo)).ToList(),
            caja.Movimientos.OrderByDescending(x => x.Fecha).Select(ConvertirMovimiento).ToList());
    }

    private static CajaCerradaResponse ConvertirCerrada(Caja caja) => new(
        caja.Id_Cajas,
        caja.MontoInicial,
        caja.SaldoCierre,
        caja.FechaApertura,
        caja.FechaCierre,
        caja.UsuarioApertura?.Nombre ?? "",
        caja.UsuarioCierre?.Nombre,
        caja.Movimientos.OrderBy(x => x.Fecha).Select(ConvertirMovimiento).ToList());

    private static MovimientoCajaResponse ConvertirMovimiento(CajaMovimiento movimiento) => new(
        movimiento.Fecha,
        movimiento.Tipo,
        movimiento.Concepto,
        movimiento.Importe,
        movimiento.MedioPago,
        movimiento.Usuario?.Nombre ?? "",
        movimiento.Id_Cajas_Movimientos,
        movimiento.Estado,
        movimiento.Manual,
        movimiento.MotivoAnulacion,
        movimiento.UsuarioAnulacion?.Nombre);
}
