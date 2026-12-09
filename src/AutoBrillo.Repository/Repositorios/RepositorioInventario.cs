using AutoBrillo.Model.Entidades;
using AutoBrillo.Model.Reglas;
using AutoBrillo.Repository.Datos;
using Microsoft.EntityFrameworkCore;

namespace AutoBrillo.Repository.Repositorios;

public interface IRepositorioInventario
{
    Task<List<MovimientoStock>> ObtenerMovimientosAsync(int? idProducto, CancellationToken ct = default);
    Task<MovimientoStock> RegistrarMovimientoAsync(int idProducto, string tipo, string origen, decimal cantidad, string? observacion, int idUsuario, CancellationToken ct = default);
    Task<List<FaltanteStock>> ObtenerFaltantesPendientesAsync(CancellationToken ct = default);
}

/// <summary>PBI-005: historial de stock y ajustes manuales.</summary>
public class RepositorioInventario(AutoBrilloDbContext contexto, ServicioOperativo operativo) : IRepositorioInventario
{
    public Task<List<MovimientoStock>> ObtenerMovimientosAsync(int? idProducto, CancellationToken ct = default) =>
        contexto.MovimientosStock.AsNoTracking().Include(x => x.Producto)
            .Where(x => idProducto == null || x.Id_Productos == idProducto)
            .OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id_Movimientos_Stock).Take(500).ToListAsync(ct);

    public async Task<MovimientoStock> RegistrarMovimientoAsync(int idProducto, string tipo, string origen, decimal cantidad, string? observacion, int idUsuario, CancellationToken ct = default)
    {
        var producto = await operativo.ObtenerProductoAsync(idProducto, ct);
        if (!ServicioOperativo.ManejaStock(producto))
            throw new ReglaNegocioException($"«{producto.Descripcion}» no maneja stock. Los servicios y adicionales no admiten ajustes de inventario.");
        var movimiento = await operativo.MoverStockAsync(idProducto, tipo, origen, cantidad, null, observacion, idUsuario, ct)
            ?? throw new ReglaNegocioException($"«{producto.Descripcion}» no maneja stock. Los servicios y adicionales no admiten ajustes de inventario.");
        await contexto.SaveChangesAsync(ct);
        return movimiento;
    }

    public Task<List<FaltanteStock>> ObtenerFaltantesPendientesAsync(CancellationToken ct = default) =>
        contexto.FaltantesStock.AsNoTracking().Include(x => x.Producto).Include(x => x.Servicio)
            .Where(x => x.Estado == "Pendiente")
            .OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id_Faltantes_Stock)
            .Take(200).ToListAsync(ct);
}
