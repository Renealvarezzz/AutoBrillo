using AutoBrillo.Api.Seguridad;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoBrillo.Api.Controllers;

/// <summary>Reportes de stock y de caja. Sin exportación a archivo.</summary>
[ApiController, Route("api/reportes")]
public class ReportesController(IRepositorioSprintTres repo) : ControllerBase
{
    [HttpGet("stock"), Authorize(Roles = RolesAutoBrillo.ReportesStock)]
    public async Task<IActionResult> Stock([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] int? idProducto, CancellationToken ct)
    {
        var reporte = await repo.ObtenerReporteStockAsync(desde, hasta, idProducto, ct);
        return Ok(new
        {
            productos = reporte.Productos.Select(p => new
            {
                p.Id_Productos,
                p.Producto,
                p.Existencia,
                p.Entradas,
                p.Salidas,
                p.Consumos,
                p.Ajustes
            }),
            faltantes = reporte.Faltantes.Select(f => new
            {
                f.Id_Faltantes_Stock,
                f.Producto,
                f.Id_Lavados,
                f.CantidadFaltante,
                f.Fecha
            })
        });
    }

    [HttpGet("caja"), Authorize(Roles = RolesAutoBrillo.AdministracionCaja)]
    public async Task<IActionResult> Caja([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, CancellationToken ct)
    {
        var reporte = await repo.ObtenerReporteCajaAsync(desde, hasta, ct);
        return Ok(new
        {
            cajas = reporte.Cajas.Select(c => new
            {
                c.Id_Cajas,
                c.FechaApertura,
                c.FechaCierre,
                c.Estado,
                c.MontoInicial,
                c.Saldo,
                medios = c.Medios.Select(m => new { m.Medio, m.Ingresos, m.Egresos })
            }),
            totales = reporte.Totales.Select(m => new { m.Medio, m.Ingresos, m.Egresos })
        });
    }
}
