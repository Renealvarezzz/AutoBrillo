using AutoBrillo.Api.Seguridad;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>Fosas del lavadero. Operación las consulta. Solo el Administrador las administra.</summary>
[ApiController, Route("api/fosas")]
public class FosasController(IRepositorioFosas fosas) : ControllerBase
{
    [HttpGet, Authorize(Roles = RolesAutoBrillo.Operacion)]
    public async Task<IActionResult> Obtener(CancellationToken ct) =>
        Ok((await fosas.ObtenerAsync(ct)).Select(f => new { f.Id_Fosas, f.Numero, f.Nombre, f.Activa }));

    [HttpPost, Authorize(Roles = RolesAutoBrillo.Administrador)]
    public async Task<IActionResult> Agregar(FosaRequest r, CancellationToken ct)
    {
        var fosa = await fosas.AgregarAsync(r.Numero, r.Nombre ?? "", ct);
        return Ok(new { fosa.Id_Fosas, fosa.Numero, fosa.Nombre, fosa.Activa });
    }

    [HttpPut("{id:int}"), Authorize(Roles = RolesAutoBrillo.Administrador)]
    public async Task<IActionResult> Actualizar(int id, FosaEdicionRequest r, CancellationToken ct)
    {
        var fosa = await fosas.ActualizarAsync(id, r.Nombre ?? "", r.Activa, ct);
        return Ok(new { fosa.Id_Fosas, fosa.Numero, fosa.Nombre, fosa.Activa });
    }

    public sealed record FosaRequest(int Numero, string? Nombre);
    public sealed record FosaEdicionRequest(string? Nombre, bool Activa);
}
