using AutoBrillo.Model.Entidades;
using AutoBrillo.Model.Reglas;
using AutoBrillo.Repository.Datos;
using Microsoft.EntityFrameworkCore;

namespace AutoBrillo.Repository.Repositorios;

public interface IRepositorioSprintTres
{
    Task<List<Lavado>> ObtenerLavadosAsync(CancellationToken ct);
    Task<Lavado> RegistrarLavadoAsync(Lavado lavado, int usuario, CancellationToken ct);
    Task<Lavado> ActualizarLavadoAsync(int id, Lavado entrada, CancellationToken ct);
    Task<IReadOnlyList<string>> FinalizarLavadoAsync(int id, int usuario, CancellationToken ct);
    Task AnularLavadoAsync(int id, string motivo, int usuario, CancellationToken ct);
    Task<List<Venta>> ObtenerVentasAsync(CancellationToken ct);
    Task<Venta> RegistrarVentaAsync(Venta venta, int usuario, CancellationToken ct);
    Task RegistrarCobroAsync(int id, string medio, decimal importe, int usuario, bool operaCaja, CancellationToken ct);
    Task AnularVentaAsync(int id, string motivo, int usuario, CancellationToken ct);
    Task<decimal> ObtenerPorcentajeAsync(CancellationToken ct);
    Task GuardarPorcentajeAsync(decimal porcentaje, int usuario, CancellationToken ct);
    Task<List<Comision>> ObtenerComisionesAsync(CancellationToken ct);
    Task<ActividadPropia> ConsultarActividadPropiaAsync(int idPersona, DateTime? desde, DateTime? hasta, CancellationToken ct);
    Task<EstadoCaja> ObtenerEstadoCajaAsync(CancellationToken ct);
    Task<Caja> AbrirCajaAsync(decimal montoInicial, int usuario, CancellationToken ct);
    Task RegistrarMovimientoCajaAsync(string tipo, string concepto, decimal importe, string medio, int usuario, CancellationToken ct);
    Task<Caja> CerrarCajaAsync(int usuario, CancellationToken ct);
    Task<AgendaReservas> ObtenerReservasAsync(DateTime? fecha, string? estado, CancellationToken ct);
    Task<Reserva> RegistrarReservaAsync(Reserva reserva, int usuario, CancellationToken ct);
    Task<Reserva> ActualizarReservaAsync(int id, Reserva entrada, CancellationToken ct);
    Task<Reserva> MarcarReservaAtendidaAsync(int id, CancellationToken ct);
    Task<EstadoCredito> ObtenerCuentasPorCobrarAsync(int? idPersona, bool soloConSaldo, CancellationToken ct);
    Task RegistrarPagoCuentaAsync(int id, string medio, decimal importe, int usuario, CancellationToken ct);
    Task AnularMovimientoCajaAsync(int id, string motivo, int usuario, CancellationToken ct);
    Task<List<AnulacionListada>> ObtenerAnulacionesAsync(DateTime? desde, DateTime? hasta, string? tipo, CancellationToken ct);
    Task<ReporteStock> ObtenerReporteStockAsync(DateTime? desde, DateTime? hasta, int? idProducto, CancellationToken ct);
    Task<ReporteCaja> ObtenerReporteCajaAsync(DateTime? desde, DateTime? hasta, CancellationToken ct);
}

public sealed record LineaStock(int Id_Productos, string Producto, decimal Existencia, decimal Entradas, decimal Salidas, decimal Consumos, decimal Ajustes);
public sealed record FaltantePendienteReporte(int Id_Faltantes_Stock, string Producto, int Id_Lavados, decimal CantidadFaltante, DateTime Fecha);
public sealed record ReporteStock(List<LineaStock> Productos, List<FaltantePendienteReporte> Faltantes);
public sealed record LineaCajaReporte(int Id_Cajas, DateTime FechaApertura, DateTime? FechaCierre, string Estado, decimal MontoInicial, decimal Saldo, IReadOnlyList<(string Medio, decimal Ingresos, decimal Egresos)> Medios);
public sealed record ReporteCaja(List<LineaCajaReporte> Cajas, IReadOnlyList<(string Medio, decimal Ingresos, decimal Egresos)> Totales);

/// <summary>Anulación de una compra, venta, lavado o movimiento manual de caja.</summary>
public sealed record AnulacionListada(string Tipo, string Referencia, DateTime Fecha, string Usuario, string Motivo);

/// <summary>Cliente con límite, deuda y crédito disponible, y las ventas a crédito que lo componen.</summary>
public sealed record ClienteCredito(int Id_Personas, string Nombre, bool Activo, decimal? LimiteCredito, decimal Deuda, decimal Disponible);
public sealed record VentaCredito(int Id_Ventas, int Id_Personas, string Cliente, DateTime Fecha, decimal Total, decimal Pagado, decimal Saldo, string Estado);
public sealed record EstadoCredito(List<ClienteCredito> Clientes, List<VentaCredito> Ventas);

/// <summary>Agenda de un día, con la hora del servidor y el lavado vinculado si existe.</summary>
public sealed record ReservaListada(Reserva Reserva, int? Id_Lavados);
public sealed record AgendaReservas(DateTime Ahora, List<ReservaListada> Reservas);

/// <summary>Caja abierta, su saldo y las cajas ya cerradas.</summary>
public sealed record EstadoCaja(Caja? Abierta, decimal Saldo, IReadOnlyList<(string Medio, decimal Saldo)> SaldosPorMedio, List<Caja> Cerradas);

/// <summary>Lavados y comisiones de una sola persona. La persona la resuelve la API, no el cliente.</summary>
public sealed record ActividadPropia(List<Lavado> Lavados, List<Comision> Comisiones, decimal TotalNoAnuladas);

public class RepositorioSprintTres(AutoBrilloDbContext db, ServicioOperativo operativo) : IRepositorioSprintTres
{
    public Task<List<Lavado>> ObtenerLavadosAsync(CancellationToken ct) => db.Lavados.AsNoTracking()
        .Include(x => x.Fosa).Include(x => x.Vehiculo).ThenInclude(x => x!.Cliente).Include(x => x.Servicios).ThenInclude(x => x.Producto)
        .Include(x => x.Participantes).ThenInclude(x => x.Persona).Include(x => x.HistorialEstados).Include(x => x.UsuarioAnulacion).OrderByDescending(x => x.Fecha).ToListAsync(ct);

    public async Task<Lavado> RegistrarLavadoAsync(Lavado lavado, int usuario, CancellationToken ct)
    {
        lavado.Fecha = ServicioOperativo.NormalizarFecha(lavado.Fecha);
        var vehiculo = await db.Vehiculos.Include(x => x.Cliente).FirstOrDefaultAsync(x => x.Id_Vehiculos == lavado.Id_Vehiculos && x.Activo && x.Cliente!.Activo, ct)
            ?? throw new ReglaNegocioException("Seleccioná un vehículo registrado y activo.");
        await AsignarFosaAsync(lavado, ct);
        var empleados = lavado.Participantes.Select(x => x.Id_Personas).Distinct().ToList();
        var empleadosValidos = await db.Personas.CountAsync(p => empleados.Contains(p.Id_Personas) && p.Activo && p.Tipos.Any(t => t.Descripcion == "Funcionario"), ct);
        if (empleados.Count == 0 || empleadosValidos != empleados.Count)
            throw new ReglaNegocioException("Seleccioná uno o más funcionarios activos.");
        if (lavado.Servicios.Count == 0 || lavado.Servicios.Count(x => !x.EsAdicional) != 1 || lavado.Servicios.Select(x => x.Id_Productos).Distinct().Count() != lavado.Servicios.Count) throw new ReglaNegocioException("El lavado debe incluir un servicio base y servicios sin duplicados.");
        var tipoVehiculo = vehiculo.Id_Tipos_Vehiculos;
        foreach (var linea in lavado.Servicios)
        {
            var producto = await operativo.ObtenerProductoAsync(linea.Id_Productos, ct);
            if (!producto.Activo) throw new ReglaNegocioException("No se puede agregar un servicio inactivo.");
            if (linea.EsAdicional && !ServicioOperativo.TieneTipo(producto, ServicioOperativo.Adicional)) throw new ReglaNegocioException($"«{producto.Descripcion}» no es un adicional.");
            if (!linea.EsAdicional && !ServicioOperativo.TieneTipo(producto, ServicioOperativo.Servicio)) throw new ReglaNegocioException("Elegí un servicio activo.");
            linea.PrecioAplicado = await operativo.ResolverPrecioAsync(linea.Id_Productos, tipoVehiculo, ct);
        }
        lavado.Estado = "Registrado"; lavado.Id_Usuarios = usuario;
        lavado.HistorialEstados.Add(new LavadoHistorialEstado { Estado = lavado.Estado, Fecha = ServicioOperativo.Ahora(), Id_Usuarios = usuario });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AsegurarSectorLibreAsync(lavado.Sector, lavado.Fecha, null, lavado.Id_Reservas, lavado.Id_Vehiculos, ct);
        db.Lavados.Add(lavado);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return lavado;
    }

    public async Task<Lavado> ActualizarLavadoAsync(int id, Lavado entrada, CancellationToken ct)
    {
        entrada.Fecha = ServicioOperativo.NormalizarFecha(entrada.Fecha);
        var lavado = await db.Lavados.Include(x => x.Servicios).Include(x => x.Participantes).FirstOrDefaultAsync(x => x.Id_Lavados == id, ct)
            ?? throw new ReglaNegocioException("Lavado no encontrado.");
        if (lavado.Estado != "Registrado") throw new ReglaNegocioException("Solo se pueden modificar lavados registrados.");
        await AsignarFosaAsync(entrada, ct);
        var empleadosPrevios = entrada.Participantes.Select(x => x.Id_Personas).Distinct().ToList();
        if (await db.Ventas.AnyAsync(v => v.Id_Lavados == id && v.Estado != "Anulada", ct))
        {
            if (!SoloCambiaFuncionarios(lavado, entrada))
                throw new ReglaNegocioException("No se puede modificar un lavado con una venta activa. Solo se pueden reasignar los funcionarios.");
            if (empleadosPrevios.Count == 0 || await db.Personas.CountAsync(p => empleadosPrevios.Contains(p.Id_Personas) && p.Activo && p.Tipos.Any(t => t.Descripcion == "Funcionario"), ct) != empleadosPrevios.Count)
                throw new ReglaNegocioException("Seleccioná uno o más funcionarios activos.");
            var actuales = lavado.Participantes.Select(p => p.Id_Personas).OrderBy(x => x).ToArray();
            var nuevos = empleadosPrevios.OrderBy(x => x).ToArray();
            if (actuales.SequenceEqual(nuevos)) return lavado;
            await using var txFuncionarios = await db.Database.BeginTransactionAsync(ct);
            db.LavadosParticipantes.RemoveRange(lavado.Participantes);
            lavado.Participantes = entrada.Participantes;
            await RecalcularComisionesAsync(id, nuevos.ToList(), ct);
            await db.SaveChangesAsync(ct);
            await txFuncionarios.CommitAsync(ct);
            return lavado;
        }
        var vehiculo = await db.Vehiculos.FirstOrDefaultAsync(x => x.Id_Vehiculos == entrada.Id_Vehiculos && x.Activo && x.Cliente!.Activo, ct)
            ?? throw new ReglaNegocioException("Seleccioná un vehículo registrado y activo.");
        await AsignarFosaAsync(entrada, ct);
        var empleados = entrada.Participantes.Select(x => x.Id_Personas).Distinct().ToList();
        if (empleados.Count == 0 || await db.Personas.CountAsync(p => empleados.Contains(p.Id_Personas) && p.Activo && p.Tipos.Any(t => t.Descripcion == "Funcionario"), ct) != empleados.Count)
            throw new ReglaNegocioException("Seleccioná uno o más funcionarios activos.");
        if (entrada.Servicios.Count == 0 || entrada.Servicios.Count(x => !x.EsAdicional) != 1 || entrada.Servicios.Select(x => x.Id_Productos).Distinct().Count() != entrada.Servicios.Count)
            throw new ReglaNegocioException("El lavado debe incluir un servicio base y servicios sin duplicados.");
        foreach (var linea in entrada.Servicios)
        {
            var producto = await operativo.ObtenerProductoAsync(linea.Id_Productos, ct);
            if (!producto.Activo || (linea.EsAdicional ? !ServicioOperativo.TieneTipo(producto, ServicioOperativo.Adicional) : !ServicioOperativo.TieneTipo(producto, ServicioOperativo.Servicio)))
                throw new ReglaNegocioException("Revisá el servicio y los adicionales seleccionados.");
            linea.PrecioAplicado = await operativo.ResolverPrecioAsync(linea.Id_Productos, vehiculo.Id_Tipos_Vehiculos, ct);
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AsegurarSectorLibreAsync(entrada.Sector, entrada.Fecha, id, entrada.Id_Reservas, entrada.Id_Vehiculos, ct);
        db.LavadosServicios.RemoveRange(lavado.Servicios); db.LavadosParticipantes.RemoveRange(lavado.Participantes);
        lavado.Id_Vehiculos = entrada.Id_Vehiculos; lavado.Sector = entrada.Sector; lavado.Id_Fosas = entrada.Id_Fosas; lavado.Fecha = entrada.Fecha;
        lavado.Id_Reservas = entrada.Id_Reservas;
        lavado.Servicios = entrada.Servicios; lavado.Participantes = entrada.Participantes;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return lavado;
    }

    public async Task<IReadOnlyList<string>> FinalizarLavadoAsync(int id, int usuario, CancellationToken ct)
    {
        var lavado = await db.Lavados.Include(x => x.Servicios).FirstOrDefaultAsync(x => x.Id_Lavados == id, ct) ?? throw new ReglaNegocioException("Lavado no encontrado.");
        if (lavado.Estado != "Registrado") throw new ReglaNegocioException("El lavado ya no está registrado.");
        var advertencias = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var linea in lavado.Servicios)
        {
            var servicio = await operativo.ObtenerProductoAsync(linea.Id_Productos, ct);
            var consumo = await db.ServiciosInsumos.AsNoTracking().Where(x => x.Id_Servicios == linea.Id_Productos).ToListAsync(ct);
            foreach (var insumo in consumo)
            {
                var producto = await operativo.ObtenerProductoAsync(insumo.Id_Insumos, ct);
                var pedida = insumo.Cantidad;
                var disponible = producto.StockActual;
                var descontar = disponible > 0 ? Math.Min(disponible, pedida) : 0m;
                if (descontar > 0)
                    await operativo.MoverStockAsync(insumo.Id_Insumos, ReglasNegocio.Salida, "Lavado", descontar, id, servicio.Descripcion, usuario, ct);
                if (pedida > descontar)
                {
                    var faltante = pedida - descontar;
                    db.FaltantesStock.Add(new FaltanteStock
                    {
                        Id_Productos = insumo.Id_Insumos,
                        Id_Lavados = id,
                        Id_Servicios = linea.Id_Productos,
                        CantidadPedida = pedida,
                        CantidadDescontada = descontar,
                        CantidadFaltante = faltante,
                        Fecha = ServicioOperativo.Ahora(),
                        Id_Usuarios = usuario,
                        Estado = "Pendiente",
                        Observacion = servicio.Descripcion
                    });
                    advertencias.Add($"Faltó stock de «{producto.Descripcion}» (servicio «{servicio.Descripcion}»): se pidieron {ReglasNegocio.TextoEntero(pedida)} y había {ReglasNegocio.TextoEntero(disponible)}. Se descontaron {ReglasNegocio.TextoEntero(descontar)} y quedó un faltante pendiente de {ReglasNegocio.TextoEntero(faltante)}.");
                }
            }
        }
        lavado.Estado = "Terminado"; lavado.FechaFinalizacion = ServicioOperativo.Ahora();
        lavado.HistorialEstados.Add(new LavadoHistorialEstado { Id_Lavados = id, Estado = lavado.Estado, Fecha = lavado.FechaFinalizacion.Value, Id_Usuarios = usuario });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return advertencias;
    }

    public async Task AnularLavadoAsync(int id, string motivo, int usuario, CancellationToken ct)
    {
        var lavado = await db.Lavados.Include(x => x.Servicios).FirstOrDefaultAsync(x => x.Id_Lavados == id, ct) ?? throw new ReglaNegocioException("Lavado no encontrado.");
        if (lavado.Estado is not ("Registrado" or "Terminado")) throw new ReglaNegocioException("Solo se puede cancelar un lavado registrado o terminado.");
        var texto = ServicioOperativo.ValidarMotivo(motivo);
        var estabaTerminado = lavado.Estado == "Terminado";
        var ventas = await db.Ventas.Include(x => x.Detalles).Include(x => x.Comisiones).Include(x => x.Cobros)
            .Where(x => x.Id_Lavados == id && x.Estado == "Registrada").ToListAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        ServicioOperativo.MarcarAnulada(lavado, "Cancelado", texto, usuario);
        if (estabaTerminado)
        {
            var salidas = await db.MovimientosStock.Where(m => m.Id_Referencia == id && m.Origen == "Lavado" && m.Tipo == ReglasNegocio.Salida).ToListAsync(ct);
            foreach (var salida in salidas)
                await operativo.MoverStockAsync(salida.Id_Productos, ReglasNegocio.Entrada, "Anulación lavado", salida.Cantidad, id, texto, usuario, ct, forzar: true);
            var faltantes = await db.FaltantesStock.Where(f => f.Id_Lavados == id && f.Estado == "Pendiente").ToListAsync(ct);
            foreach (var faltante in faltantes) faltante.Estado = "Anulado";
        }
        lavado.HistorialEstados.Add(new LavadoHistorialEstado { Id_Lavados = id, Estado = lavado.Estado, Fecha = ServicioOperativo.Ahora(), Id_Usuarios = usuario });
        foreach (var venta in ventas) await AplicarAnulacionVentaAsync(venta, texto, usuario, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public Task<List<Venta>> ObtenerVentasAsync(CancellationToken ct) => db.Ventas.AsNoTracking().Include(x => x.Usuario).Include(x => x.UsuarioAnulacion).Include(x => x.Cliente).Include(x => x.Lavado).Include(x => x.Detalles).ThenInclude(x => x.Producto).Include(x => x.Cobros).OrderByDescending(x => x.Fecha).ToListAsync(ct);

    public async Task<Venta> RegistrarVentaAsync(Venta venta, int usuario, CancellationToken ct)
    {
        if (venta.Condicion is not ("Contado" or "Crédito")) throw new ReglaNegocioException("La condición debe ser Contado o Crédito.");
        if (venta.Detalles.Count == 0) throw new ReglaNegocioException("Agregá al menos un producto o servicio.");
        Lavado? lavadoAsociado = null;
        if (venta.Id_Lavados is int idLavadoAsociado)
        {
            lavadoAsociado = await db.Lavados.Include(x => x.Servicios).FirstOrDefaultAsync(x => x.Id_Lavados == idLavadoAsociado, ct)
                ?? throw new ReglaNegocioException("El lavado asociado no está disponible.");
            var tieneVentaActiva = await db.Ventas.AnyAsync(v => v.Id_Lavados == idLavadoAsociado && v.Estado != "Anulada", ct);
            if (!ReglasNegocio.LavadoDisponibleParaVenta(lavadoAsociado.Estado, tieneVentaActiva))
                throw new ReglaNegocioException(tieneVentaActiva ? "Ese lavado ya tiene una venta activa." : "El lavado asociado no está disponible.");
            var servicioLavado = lavadoAsociado.Servicios.Single(x => !x.EsAdicional);
            var lineasServicio = venta.Detalles.Where(x => x.Id_Productos == servicioLavado.Id_Productos).ToList();
            if (lineasServicio.Count != 1 || lineasServicio[0].Cantidad != 1)
                throw new ReglaNegocioException("La venta asociada debe incluir el servicio del lavado.");
        }
        var subtotalesComision = new List<decimal>();
        foreach (var d in venta.Detalles)
        {
            if (d.Cantidad <= 0 || d.Cantidad != decimal.Truncate(d.Cantidad)) throw new ReglaNegocioException("La cantidad debe ser un entero mayor a cero.");
            var p = await operativo.ObtenerProductoAsync(d.Id_Productos, ct);
            if (!p.Activo) throw new ReglaNegocioException($"«{p.Descripcion}» está inactivo.");
            if (!ServicioOperativo.EsVendible(p)) throw new ReglaNegocioException($"«{p.Descripcion}» es un insumo de uso interno y no se puede vender.");
            var aplicado = lavadoAsociado?.Servicios.FirstOrDefault(x => x.Id_Productos == d.Id_Productos);
            d.PrecioUnitario = aplicado?.PrecioAplicado ?? p.PrecioDeVenta;
            if (d.PrecioUnitario < 0 || d.PrecioUnitario != decimal.Truncate(d.PrecioUnitario)) throw new ReglaNegocioException("El precio del producto debe ser un entero no negativo.");
            d.Subtotal = d.Cantidad * d.PrecioUnitario;
            if (ServicioOperativo.TieneTipo(p, ServicioOperativo.Servicio) || ServicioOperativo.TieneTipo(p, ServicioOperativo.Adicional))
                subtotalesComision.Add(d.Subtotal);
        }
        venta.Fecha = ServicioOperativo.Ahora(); venta.Estado = "Registrada"; venta.Id_Usuarios = usuario; venta.Total = venta.Detalles.Sum(x => x.Subtotal);
        if (venta.Id_Personas is 0) venta.Id_Personas = null;
        if (venta.Condicion == ReglasNegocio.CondicionCredito)
            await ValidarCreditoDeVentaAsync(venta, ct);
        else
            venta.Id_Personas = null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.Ventas.Add(venta); await db.SaveChangesAsync(ct);
            if (venta.Id_Lavados is int idLavadoComision)
            {
                var lavadoParaComision = await db.Lavados.Include(x => x.Participantes).FirstAsync(x => x.Id_Lavados == idLavadoComision, ct);
                var porcentaje = await ObtenerPorcentajeAsync(ct);
                var participantes = lavadoParaComision.Participantes.Select(x => x.Id_Personas).Distinct().OrderBy(x => x).ToList();
                var importes = ReglasNegocio.RepartirComision(ReglasNegocio.SumarBaseComision(subtotalesComision), porcentaje, participantes.Count);
                db.Comisiones.AddRange(participantes.Select((idPersona, indice) => new Comision { Id_Ventas = venta.Id_Ventas, Id_Personas = idPersona, PorcentajeAplicado = porcentaje, Importe = importes[indice] }));
            }
            foreach (var d in venta.Detalles)
                if (ServicioOperativo.ManejaStock(await operativo.ObtenerProductoAsync(d.Id_Productos, ct))) await operativo.MoverStockAsync(d.Id_Productos, ReglasNegocio.Salida, "Venta", d.Cantidad, venta.Id_Ventas, null, usuario, ct);
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return venta;
        }
        catch (DbUpdateException ex) when (EsVentaDuplicada(ex))
        {
            throw new ReglaNegocioException("Ese lavado ya tiene una venta activa.");
        }
    }

    public async Task RegistrarCobroAsync(int id, string medio, decimal importe, int usuario, bool operaCaja, CancellationToken ct)
    {
        if (medio is not ("Efectivo" or "Débito" or "Crédito")) throw new ReglaNegocioException("Medio de pago inválido.");
        if (importe <= 0 || importe != decimal.Truncate(importe)) throw new ReglaNegocioException("El importe del cobro debe ser un entero mayor a cero.");
        var venta = await db.Ventas.Include(x => x.Cobros).FirstOrDefaultAsync(x => x.Id_Ventas == id && x.Estado == "Registrada", ct) ?? throw new ReglaNegocioException("Venta no encontrada o anulada.");
        if (importe + venta.Cobros.Sum(x => x.Importe) > venta.Total) throw new ReglaNegocioException("El cobro supera el saldo de la venta.");
        var esContado = venta.Condicion == ReglasNegocio.CondicionContado;
        if (!operaCaja)
            throw new ReglaNegocioException(esContado
                ? "Solo Administrador y Caja pueden cobrar una venta al contado."
                : "Solo Administrador y Caja pueden registrar un pago.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var caja = await db.Cajas.FirstOrDefaultAsync(x => x.Estado == "Abierta", ct)
            ?? throw new ReglaNegocioException(esContado
                ? "No hay una caja abierta. Abrí la caja antes de cobrar al contado."
                : "No hay una caja abierta. Abrí la caja antes de registrar el pago.");

        var cobro = new Cobro { Id_Ventas = id, Fecha = ServicioOperativo.Ahora(), MedioPago = medio, Importe = importe, Id_Usuarios = usuario };
        db.Cobros.Add(cobro);
        await db.SaveChangesAsync(ct);
        db.CajasMovimientos.Add(new CajaMovimiento
        {
            Id_Cajas = caja.Id_Cajas,
            Fecha = cobro.Fecha,
            Tipo = ReglasNegocio.IngresoCaja,
            Concepto = esContado ? $"Cobro de la venta #{id}" : $"Pago de la venta #{id}",
            Importe = importe,
            MedioPago = medio,
            Id_Usuarios = usuario,
            Id_Cobros = cobro.Id_Cobros,
            Id_Ventas = id
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RegistrarPagoCuentaAsync(int id, string medio, decimal importe, int usuario, CancellationToken ct)
    {
        var venta = await db.Ventas.AsNoTracking().FirstOrDefaultAsync(x => x.Id_Ventas == id, ct)
            ?? throw new ReglaNegocioException("Venta no encontrada o anulada.");
        if (venta.Estado != "Registrada") throw new ReglaNegocioException("Venta no encontrada o anulada.");
        if (venta.Condicion != ReglasNegocio.CondicionCredito) throw new ReglaNegocioException("Esa venta no es a crédito.");
        await RegistrarCobroAsync(id, medio, importe, usuario, true, ct);
    }

    public async Task<EstadoCredito> ObtenerCuentasPorCobrarAsync(int? idPersona, bool soloConSaldo, CancellationToken ct)
    {
        var clientes = await db.Personas.AsNoTracking().Include(p => p.Tipos)
            .Where(p => p.Tipos.Any(t => t.Descripcion == "Cliente"))
            .Where(p => idPersona == null || p.Id_Personas == idPersona)
            .OrderBy(p => p.Nombre)
            .ToListAsync(ct);
        var ids = clientes.Select(c => c.Id_Personas).ToList();
        var ventas = await db.Ventas.AsNoTracking().Include(v => v.Cobros).Include(v => v.Cliente)
            .Where(v => v.Condicion == ReglasNegocio.CondicionCredito && v.Id_Personas != null && ids.Contains(v.Id_Personas.Value))
            .OrderByDescending(v => v.Fecha)
            .ToListAsync(ct);
        var deudaPorCliente = ventas.Where(v => v.Estado != ReglasNegocio.VentaAnulada)
            .GroupBy(v => v.Id_Personas!.Value)
            .ToDictionary(g => g.Key, g => ReglasNegocio.DeudaPendiente(g.Select(v => (v.Condicion, v.Estado, v.Total, v.Cobros.Sum(c => c.Importe)))));
        var listaClientes = clientes.Select(c =>
        {
            var deuda = deudaPorCliente.GetValueOrDefault(c.Id_Personas);
            return new ClienteCredito(c.Id_Personas, c.Nombre, c.Activo, c.LimiteCredito, deuda, ReglasNegocio.CreditoDisponible(c.LimiteCredito, deuda));
        }).ToList();
        var listaVentas = ventas.Select(v =>
        {
            var pagado = v.Cobros.Sum(c => c.Importe);
            var saldo = v.Estado == ReglasNegocio.VentaAnulada ? 0m : v.Total - pagado;
            return new VentaCredito(v.Id_Ventas, v.Id_Personas!.Value, v.Cliente?.Nombre ?? "", v.Fecha, v.Total, pagado, saldo, v.Estado);
        }).Where(v => !soloConSaldo || v.Saldo > 0).ToList();
        return new EstadoCredito(listaClientes, listaVentas);
    }

    private async Task ValidarCreditoDeVentaAsync(Venta venta, CancellationToken ct)
    {
        if (venta.Id_Personas is not int idCliente)
            throw new ReglaNegocioException("Una venta a crédito exige un cliente registrado y activo.");
        var cliente = await db.Personas.Include(p => p.Tipos).FirstOrDefaultAsync(p => p.Id_Personas == idCliente, ct);
        var activo = cliente is { Activo: true } && cliente.Tipos.Any(t => t.Descripcion == "Cliente");
        var deuda = activo ? await DeudaPendienteClienteAsync(idCliente, ct) : 0m;
        ReglasNegocio.ValidarVentaACredito(activo, cliente?.LimiteCredito, deuda, venta.Total);
    }

    private async Task<decimal> DeudaPendienteClienteAsync(int idPersona, CancellationToken ct)
    {
        var ventas = await db.Ventas.AsNoTracking().Include(v => v.Cobros)
            .Where(v => v.Id_Personas == idPersona && v.Condicion == ReglasNegocio.CondicionCredito && v.Estado != ReglasNegocio.VentaAnulada)
            .ToListAsync(ct);
        return ReglasNegocio.DeudaPendiente(ventas.Select(v => (v.Condicion, v.Estado, v.Total, v.Cobros.Sum(c => c.Importe))));
    }

    public async Task AnularVentaAsync(int id, string motivo, int usuario, CancellationToken ct)
    {
        var venta = await db.Ventas.Include(x => x.Detalles).Include(x => x.Comisiones).Include(x => x.Cobros).FirstOrDefaultAsync(x => x.Id_Ventas == id, ct) ?? throw new ReglaNegocioException("Venta no encontrada.");
        var texto = ServicioOperativo.ValidarMotivo(motivo);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AplicarAnulacionVentaAsync(venta, texto, usuario, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task AplicarAnulacionVentaAsync(Venta venta, string motivo, int usuario, CancellationToken ct)
    {
        await CompensarCobrosEnCajaAsync(venta, usuario, ct);
        ServicioOperativo.MarcarAnulada(venta, "Anulada", motivo, usuario);
        foreach (var c in venta.Comisiones) c.Anulada = true;
        foreach (var d in venta.Detalles)
            if (ServicioOperativo.ManejaStock(await operativo.ObtenerProductoAsync(d.Id_Productos, ct))) await operativo.MoverStockAsync(d.Id_Productos, ReglasNegocio.Entrada, "Anulación venta", d.Cantidad, venta.Id_Ventas, motivo, usuario, ct, forzar: true);
    }

    private static bool EsVentaDuplicada(DbUpdateException ex) =>
        ex.InnerException?.Message.Contains("ux_ventas_lavado_activa", StringComparison.OrdinalIgnoreCase) == true;

    public async Task<decimal> ObtenerPorcentajeAsync(CancellationToken ct) => await db.ConfiguracionesComision.Select(x => (decimal?)x.Porcentaje).FirstOrDefaultAsync(ct) ?? 30m;
    public async Task GuardarPorcentajeAsync(decimal porcentaje, int usuario, CancellationToken ct)
    {
        if (porcentaje < 0 || porcentaje > 100) throw new ReglaNegocioException("El porcentaje debe estar entre 0 y 100.");
        var cfg = await db.ConfiguracionesComision.FirstOrDefaultAsync(ct);
        if (cfg is null) db.ConfiguracionesComision.Add(new() { Id_Configuracion_Comision = 1, Porcentaje = porcentaje, Id_Usuarios = usuario, FechaActualizacion = ServicioOperativo.Ahora() });
        else { cfg.Porcentaje = porcentaje; cfg.Id_Usuarios = usuario; cfg.FechaActualizacion = ServicioOperativo.Ahora(); }
        await db.SaveChangesAsync(ct);
    }
    public Task<List<Comision>> ObtenerComisionesAsync(CancellationToken ct) => db.Comisiones.AsNoTracking().Include(x => x.Persona).Include(x => x.Venta).OrderByDescending(x => x.Id_Comisiones).ToListAsync(ct);

    public async Task<ActividadPropia> ConsultarActividadPropiaAsync(int idPersona, DateTime? desde, DateTime? hasta, CancellationToken ct)
    {
        var diaDesde = Dia(desde);
        var diaHasta = Dia(hasta);
        if (diaDesde is not null && diaHasta is not null && diaHasta < diaDesde)
            throw new ReglaNegocioException("La fecha hasta no puede ser anterior a la fecha desde.");

        var lavados = await db.Lavados.AsNoTracking()
            .Include(x => x.Vehiculo)
            .Include(x => x.Servicios).ThenInclude(x => x.Producto)
            .Where(x => x.Participantes.Any(p => p.Id_Personas == idPersona))
            .OrderByDescending(x => x.Fecha)
            .ToListAsync(ct);

        var comisiones = db.Comisiones.AsNoTracking().Include(x => x.Venta).Where(x => x.Id_Personas == idPersona);
        if (diaDesde is not null) comisiones = comisiones.Where(x => x.Venta!.Fecha >= diaDesde);
        if (diaHasta is not null)
        {
            var fin = diaHasta.Value.AddDays(1);
            comisiones = comisiones.Where(x => x.Venta!.Fecha < fin);
        }

        var lista = await comisiones.OrderByDescending(x => x.Venta!.Fecha).ThenByDescending(x => x.Id_Comisiones).ToListAsync(ct);
        return new ActividadPropia(lavados, lista, lista.Where(x => !x.Anulada).Sum(x => x.Importe));
    }

    private static DateTime? Dia(DateTime? fecha) =>
        fecha is null ? null : ServicioOperativo.NormalizarFecha(fecha.Value).Date;

    public async Task<EstadoCaja> ObtenerEstadoCajaAsync(CancellationToken ct)
    {
        var abierta = await db.Cajas.AsNoTracking()
            .Include(x => x.UsuarioApertura)
            .Include(x => x.Movimientos).ThenInclude(x => x.Usuario)
            .Include(x => x.Movimientos).ThenInclude(x => x.UsuarioAnulacion)
            .FirstOrDefaultAsync(x => x.Estado == "Abierta", ct);
        var cerradas = await db.Cajas.AsNoTracking()
            .Include(x => x.UsuarioApertura)
            .Include(x => x.UsuarioCierre)
            .Include(x => x.Movimientos).ThenInclude(x => x.Usuario)
            .Include(x => x.Movimientos).ThenInclude(x => x.UsuarioAnulacion)
            .Where(x => x.Estado == "Cerrada")
            .OrderByDescending(x => x.FechaCierre)
            .Take(30)
            .ToListAsync(ct);
        if (abierta is null) return new EstadoCaja(null, 0, ReglasNegocio.CalcularSaldoPorMedio(0, []), cerradas);
        var vigentes = Vigentes(abierta.Movimientos);
        var pares = vigentes.Select(m => (m.Tipo, m.Importe));
        var medios = vigentes.Select(m => (m.Tipo, m.MedioPago, m.Importe));
        return new EstadoCaja(abierta, ReglasNegocio.CalcularSaldoCaja(abierta.MontoInicial, pares), ReglasNegocio.CalcularSaldoPorMedio(abierta.MontoInicial, medios), cerradas);
    }

    public async Task<Caja> AbrirCajaAsync(decimal montoInicial, int usuario, CancellationToken ct)
    {
        if (montoInicial < 0 || montoInicial != decimal.Truncate(montoInicial))
            throw new ReglaNegocioException("El monto inicial debe ser un entero no negativo.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Cajas.AnyAsync(x => x.Estado == "Abierta", ct))
            throw new ReglaNegocioException("Ya hay una caja abierta.");
        var caja = new Caja
        {
            MontoInicial = montoInicial,
            FechaApertura = ServicioOperativo.Ahora(),
            Id_Usuarios_Apertura = usuario,
            Estado = "Abierta"
        };
        db.Cajas.Add(caja);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return caja;
        }
        catch (DbUpdateException)
        {
            throw new ReglaNegocioException("Ya hay una caja abierta.");
        }
    }

    public async Task RegistrarMovimientoCajaAsync(string tipo, string concepto, decimal importe, string medio, int usuario, CancellationToken ct)
    {
        var texto = ValidarMovimiento(tipo, concepto, importe, medio);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var caja = await db.Cajas.FirstOrDefaultAsync(x => x.Estado == "Abierta", ct)
            ?? throw new ReglaNegocioException("No hay una caja abierta.");
        if (tipo == ReglasNegocio.EgresoCaja)
            await AsegurarSaldoMedioAsync(caja, medio, importe, ct);
        db.CajasMovimientos.Add(new CajaMovimiento
        {
            Id_Cajas = caja.Id_Cajas,
            Fecha = ServicioOperativo.Ahora(),
            Tipo = tipo,
            Concepto = texto,
            Importe = importe,
            MedioPago = medio,
            Id_Usuarios = usuario
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<Caja> CerrarCajaAsync(int usuario, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var caja = await db.Cajas.Include(x => x.Movimientos).FirstOrDefaultAsync(x => x.Estado == "Abierta", ct)
            ?? throw new ReglaNegocioException("No hay una caja abierta.");
        caja.SaldoCierre = ReglasNegocio.CalcularSaldoCaja(caja.MontoInicial, Vigentes(caja.Movimientos).Select(m => (m.Tipo, m.Importe)));
        caja.FechaCierre = ServicioOperativo.Ahora();
        caja.Id_Usuarios_Cierre = usuario;
        caja.Estado = "Cerrada";
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return caja;
    }

    private static bool SoloCambiaFuncionarios(Lavado actual, Lavado entrada)
    {
        if (actual.Id_Vehiculos != entrada.Id_Vehiculos || actual.Sector != entrada.Sector || actual.Fecha != entrada.Fecha || actual.Id_Reservas != entrada.Id_Reservas)
            return false;
        var serviciosActuales = actual.Servicios.Select(s => (s.Id_Productos, s.EsAdicional)).OrderBy(x => x.Id_Productos).ThenBy(x => x.EsAdicional);
        var serviciosNuevos = entrada.Servicios.Select(s => (s.Id_Productos, s.EsAdicional)).OrderBy(x => x.Id_Productos).ThenBy(x => x.EsAdicional);
        return serviciosActuales.SequenceEqual(serviciosNuevos);
    }

    private async Task RecalcularComisionesAsync(int idLavado, List<int> empleados, CancellationToken ct)
    {
        var ordenados = empleados.Distinct().OrderBy(x => x).ToList();
        var ventas = await db.Ventas
            .Include(v => v.Detalles).ThenInclude(d => d.Producto).ThenInclude(p => p!.Tipos)
            .Include(v => v.Comisiones)
            .Where(v => v.Id_Lavados == idLavado && v.Estado != "Anulada")
            .ToListAsync(ct);
        foreach (var venta in ventas)
        {
            var vigentes = venta.Comisiones.Where(c => !c.Anulada).ToList();
            var porcentaje = vigentes.Count > 0 ? vigentes[0].PorcentajeAplicado : await ObtenerPorcentajeAsync(ct);
            var subtotales = new List<decimal>();
            foreach (var detalle in venta.Detalles)
            {
                var producto = detalle.Producto ?? await operativo.ObtenerProductoAsync(detalle.Id_Productos, ct);
                if (ServicioOperativo.TieneTipo(producto, ServicioOperativo.Servicio) || ServicioOperativo.TieneTipo(producto, ServicioOperativo.Adicional))
                    subtotales.Add(detalle.Subtotal);
            }
            var importes = ReglasNegocio.RepartirComision(ReglasNegocio.SumarBaseComision(subtotales), porcentaje, ordenados.Count);
            db.Comisiones.RemoveRange(vigentes);
            for (var i = 0; i < ordenados.Count; i++)
                db.Comisiones.Add(new Comision { Id_Ventas = venta.Id_Ventas, Id_Personas = ordenados[i], PorcentajeAplicado = porcentaje, Importe = importes[i] });
        }
    }

    private async Task AsegurarSaldoMedioAsync(Caja caja, string medio, decimal importe, CancellationToken ct)
    {
        var movimientos = await db.CajasMovimientos.Where(m => m.Id_Cajas == caja.Id_Cajas && m.Estado != ReglasNegocio.MovimientoAnulado).ToListAsync(ct);
        var saldos = ReglasNegocio.CalcularSaldoPorMedio(caja.MontoInicial, movimientos.Select(m => (m.Tipo, m.MedioPago, m.Importe)));
        var disponible = saldos.Single(x => x.Medio == medio).Saldo;
        if (importe > disponible)
            throw new ReglaNegocioException($"El egreso supera el saldo de {medio}: hay {ReglasNegocio.TextoEntero(disponible)} y se pidieron {ReglasNegocio.TextoEntero(importe)}.");
    }

    private async Task CompensarCobrosEnCajaAsync(Venta venta, int usuario, CancellationToken ct)
    {
        if (venta.Cobros.Count == 0) return;
        var ids = venta.Cobros.Select(c => c.Id_Cobros).ToList();
        var ingresos = await db.CajasMovimientos.Where(m => m.Id_Cobros != null && ids.Contains(m.Id_Cobros.Value) && m.Tipo == ReglasNegocio.IngresoCaja).ToListAsync(ct);
        if (ingresos.Count == 0) return;
        var idCajas = ingresos.Select(m => m.Id_Cajas).Distinct().ToList();
        var cajas = await db.Cajas.Where(c => idCajas.Contains(c.Id_Cajas)).ToListAsync(ct);
        if (cajas.Any(c => c.Estado != "Abierta"))
            throw new ReglaNegocioException("No se puede anular: el cobro está en una caja cerrada.");
        foreach (var ingreso in ingresos)
        {
            db.CajasMovimientos.Add(new CajaMovimiento
            {
                Id_Cajas = ingreso.Id_Cajas,
                Fecha = ServicioOperativo.Ahora(),
                Tipo = ReglasNegocio.EgresoCaja,
                Concepto = $"Anulación del cobro de la venta #{venta.Id_Ventas}",
                Importe = ingreso.Importe,
                MedioPago = ingreso.MedioPago,
                Id_Usuarios = usuario,
                Id_Cobros = ingreso.Id_Cobros,
                Id_Ventas = venta.Id_Ventas
            });
        }
    }

    public async Task AnularMovimientoCajaAsync(int id, string motivo, int usuario, CancellationToken ct)
    {
        var texto = ServicioOperativo.ValidarMotivo(motivo);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var movimiento = await db.CajasMovimientos.FirstOrDefaultAsync(m => m.Id_Cajas_Movimientos == id, ct)
            ?? throw new ReglaNegocioException("Movimiento de caja no encontrado.");
        if (!movimiento.Manual) throw new ReglaNegocioException("Solo se pueden anular movimientos manuales de caja.");
        if (movimiento.Estado == ReglasNegocio.MovimientoAnulado) throw new ReglaNegocioException("El movimiento ya estaba anulado.");
        var caja = await db.Cajas.FirstAsync(c => c.Id_Cajas == movimiento.Id_Cajas, ct);
        if (caja.Estado != "Abierta") throw new ReglaNegocioException("Solo se anula un movimiento mientras su caja está abierta.");
        movimiento.Estado = ReglasNegocio.MovimientoAnulado;
        movimiento.FechaAnulacion = ServicioOperativo.Ahora();
        movimiento.Id_Usuarios_Anulacion = usuario;
        movimiento.MotivoAnulacion = texto;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<List<AnulacionListada>> ObtenerAnulacionesAsync(DateTime? desde, DateTime? hasta, string? tipo, CancellationToken ct)
    {
        var diaDesde = Dia(desde);
        var diaHasta = Dia(hasta);
        if (diaDesde is not null && diaHasta is not null && diaHasta < diaDesde)
            throw new ReglaNegocioException("La fecha hasta no puede ser anterior a la fecha desde.");
        var fin = diaHasta?.AddDays(1);
        var pedido = string.IsNullOrWhiteSpace(tipo) ? null : tipo.Trim();
        if (pedido is not null && pedido is not ("Compra" or "Venta" or "Lavado" or "Movimiento de caja"))
            throw new ReglaNegocioException("El tipo de anulación no es válido.");

        var lista = new List<AnulacionListada>();
        if (pedido is null or "Compra")
        {
            var compras = db.Compras.AsNoTracking().Include(c => c.UsuarioAnulacion).Where(c => c.Estado == "Anulada" && c.FechaAnulacion != null);
            if (diaDesde is not null) compras = compras.Where(c => c.FechaAnulacion >= diaDesde);
            if (fin is not null) compras = compras.Where(c => c.FechaAnulacion < fin);
            lista.AddRange((await compras.ToListAsync(ct)).Select(c => new AnulacionListada("Compra", $"Compra #{c.Id_Compras}", c.FechaAnulacion!.Value, c.UsuarioAnulacion?.Nombre ?? "", c.MotivoAnulacion ?? "")));
        }
        if (pedido is null or "Venta")
        {
            var ventas = db.Ventas.AsNoTracking().Include(v => v.UsuarioAnulacion).Where(v => v.Estado == "Anulada" && v.FechaAnulacion != null);
            if (diaDesde is not null) ventas = ventas.Where(v => v.FechaAnulacion >= diaDesde);
            if (fin is not null) ventas = ventas.Where(v => v.FechaAnulacion < fin);
            lista.AddRange((await ventas.ToListAsync(ct)).Select(v => new AnulacionListada("Venta", $"Venta #{v.Id_Ventas}", v.FechaAnulacion!.Value, v.UsuarioAnulacion?.Nombre ?? "", v.MotivoAnulacion ?? "")));
        }
        if (pedido is null or "Lavado")
        {
            var lavados = db.Lavados.AsNoTracking().Include(l => l.UsuarioAnulacion).Where(l => l.Estado == "Cancelado" && l.FechaAnulacion != null);
            if (diaDesde is not null) lavados = lavados.Where(l => l.FechaAnulacion >= diaDesde);
            if (fin is not null) lavados = lavados.Where(l => l.FechaAnulacion < fin);
            lista.AddRange((await lavados.ToListAsync(ct)).Select(l => new AnulacionListada("Lavado", $"Lavado #{l.Id_Lavados}", l.FechaAnulacion!.Value, l.UsuarioAnulacion?.Nombre ?? "", l.MotivoAnulacion ?? "")));
        }
        if (pedido is null or "Movimiento de caja")
        {
            var movimientos = db.CajasMovimientos.AsNoTracking().Include(m => m.UsuarioAnulacion).Where(m => m.Estado == ReglasNegocio.MovimientoAnulado && m.FechaAnulacion != null);
            if (diaDesde is not null) movimientos = movimientos.Where(m => m.FechaAnulacion >= diaDesde);
            if (fin is not null) movimientos = movimientos.Where(m => m.FechaAnulacion < fin);
            lista.AddRange((await movimientos.ToListAsync(ct)).Select(m => new AnulacionListada("Movimiento de caja", $"Movimiento #{m.Id_Cajas_Movimientos}", m.FechaAnulacion!.Value, m.UsuarioAnulacion?.Nombre ?? "", m.MotivoAnulacion ?? "")));
        }

        return lista.OrderByDescending(x => x.Fecha).ThenBy(x => x.Tipo).ToList();
    }

    public async Task<ReporteStock> ObtenerReporteStockAsync(DateTime? desde, DateTime? hasta, int? idProducto, CancellationToken ct)
    {
        var (diaDesde, fin) = Rango(desde, hasta);
        var productos = await db.Productos.AsNoTracking().Include(p => p.Tipos)
            .Where(p => idProducto == null || p.Id_Productos == idProducto)
            .OrderBy(p => p.Descripcion)
            .ToListAsync(ct);
        productos = productos.Where(ServicioOperativo.ManejaStock).ToList();
        var ids = productos.Select(p => p.Id_Productos).ToList();
        var movimientos = db.MovimientosStock.AsNoTracking().Where(m => ids.Contains(m.Id_Productos));
        if (diaDesde is not null) movimientos = movimientos.Where(m => m.Fecha >= diaDesde);
        if (fin is not null) movimientos = movimientos.Where(m => m.Fecha < fin);
        var porProducto = (await movimientos.ToListAsync(ct)).GroupBy(m => m.Id_Productos).ToDictionary(g => g.Key, g => g.ToList());
        var lineas = productos.Select(p =>
        {
            var delProducto = porProducto.GetValueOrDefault(p.Id_Productos) ?? [];
            var sumas = ReglasNegocio.SumarClasesStock(delProducto.Select(m => (m.Tipo, m.Origen, m.Cantidad)));
            return new LineaStock(p.Id_Productos, p.Descripcion, p.StockActual, sumas.Entradas, sumas.Salidas, sumas.Consumos, sumas.Ajustes);
        }).ToList();

        var faltantes = db.FaltantesStock.AsNoTracking().Include(f => f.Producto)
            .Where(f => f.Estado == "Pendiente" && ids.Contains(f.Id_Productos));
        if (diaDesde is not null) faltantes = faltantes.Where(f => f.Fecha >= diaDesde);
        if (fin is not null) faltantes = faltantes.Where(f => f.Fecha < fin);
        var listaFaltantes = (await faltantes.OrderByDescending(f => f.Fecha).ToListAsync(ct))
            .Select(f => new FaltantePendienteReporte(f.Id_Faltantes_Stock, f.Producto?.Descripcion ?? "", f.Id_Lavados, f.CantidadFaltante, f.Fecha))
            .ToList();
        return new ReporteStock(lineas, listaFaltantes);
    }

    public async Task<ReporteCaja> ObtenerReporteCajaAsync(DateTime? desde, DateTime? hasta, CancellationToken ct)
    {
        var (diaDesde, fin) = Rango(desde, hasta);
        var consulta = db.Cajas.AsNoTracking().Include(c => c.Movimientos).AsQueryable();
        if (diaDesde is not null) consulta = consulta.Where(c => c.FechaCierre == null || c.FechaCierre >= diaDesde);
        if (fin is not null) consulta = consulta.Where(c => c.FechaApertura < fin);
        var cajas = await consulta.OrderByDescending(c => c.FechaApertura).ToListAsync(ct);
        var lineas = cajas.Select(c =>
        {
            var resumen = ReglasNegocio.ResumirCaja(c.MontoInicial, c.Movimientos.Select(m => (m.Tipo, m.MedioPago, m.Importe, m.Estado == ReglasNegocio.MovimientoAnulado)));
            return new LineaCajaReporte(c.Id_Cajas, c.FechaApertura, c.FechaCierre, c.Estado, c.MontoInicial, resumen.Saldo, resumen.Medios);
        }).ToList();
        var totales = new[] { "Efectivo", "Débito", "Crédito" }.Select(medio => (
            medio,
            lineas.Sum(c => c.Medios.Single(x => x.Medio == medio).Ingresos),
            lineas.Sum(c => c.Medios.Single(x => x.Medio == medio).Egresos))).ToList();
        return new ReporteCaja(lineas, totales);
    }

    private (DateTime? Desde, DateTime? Fin) Rango(DateTime? desde, DateTime? hasta)
    {
        var diaDesde = Dia(desde);
        var diaHasta = Dia(hasta);
        if (diaDesde is not null && diaHasta is not null && diaHasta < diaDesde)
            throw new ReglaNegocioException("La fecha hasta no puede ser anterior a la fecha desde.");
        return (diaDesde, diaHasta?.AddDays(1));
    }

    private static IEnumerable<CajaMovimiento> Vigentes(IEnumerable<CajaMovimiento> movimientos) =>
        movimientos.Where(m => m.Estado != ReglasNegocio.MovimientoAnulado);

    private static string ValidarMovimiento(string tipo, string? concepto, decimal importe, string medio)
    {
        if (tipo is not (ReglasNegocio.IngresoCaja or ReglasNegocio.EgresoCaja))
            throw new ReglaNegocioException("El tipo de movimiento debe ser Ingreso o Egreso.");
        if (medio is not ("Efectivo" or "Débito" or "Crédito")) throw new ReglaNegocioException("Medio de pago inválido.");
        if (importe <= 0 || importe != decimal.Truncate(importe))
            throw new ReglaNegocioException("El importe del movimiento debe ser un entero mayor a cero.");
        var texto = concepto?.Trim() ?? "";
        if (texto.Length < 3) throw new ReglaNegocioException("Indicá el concepto del movimiento.");
        return texto.Length > 250 ? texto[..250] : texto;
    }

    public async Task<AgendaReservas> ObtenerReservasAsync(DateTime? fecha, string? estado, CancellationToken ct)
    {
        await ExpirarReservasAsync(ct);
        var ahora = ServicioOperativo.Ahora();
        var consulta = db.Reservas.AsNoTracking().Include(x => x.Cliente).Include(x => x.Vehiculo).Include(x => x.Fosa).AsQueryable();
        if (fecha is not null || string.IsNullOrWhiteSpace(estado))
        {
            var dia = (fecha is null ? ahora : ServicioOperativo.NormalizarFecha(fecha.Value)).Date;
            var fin = dia.AddDays(1);
            consulta = consulta.Where(x => x.Fecha >= dia && x.Fecha < fin);
        }
        if (!string.IsNullOrWhiteSpace(estado)) consulta = consulta.Where(x => x.Estado == estado);
        var reservas = await consulta.OrderBy(x => x.Fecha).ThenBy(x => x.Sector).ToListAsync(ct);
        var ids = reservas.Select(x => x.Id_Reservas).ToList();
        var lavados = await db.Lavados.AsNoTracking()
            .Where(x => x.Id_Reservas != null && ids.Contains(x.Id_Reservas.Value) && x.Estado != "Cancelado")
            .Select(x => new { x.Id_Reservas, x.Id_Lavados })
            .ToListAsync(ct);
        var porReserva = lavados.GroupBy(x => x.Id_Reservas!.Value).ToDictionary(x => x.Key, x => x.First().Id_Lavados);
        return new AgendaReservas(ahora, reservas.Select(x => new ReservaListada(x, porReserva.TryGetValue(x.Id_Reservas, out var idLavado) ? idLavado : null)).ToList());
    }

    public async Task<Reserva> RegistrarReservaAsync(Reserva reserva, int usuario, CancellationToken ct)
    {
        reserva.Fecha = ServicioOperativo.NormalizarFecha(reserva.Fecha);
        await ValidarDatosReservaAsync(reserva, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ExpirarReservasAsync(ct);
        await AsegurarHuecoReservaAsync(reserva.Sector, reserva.Fecha, null, ct);
        reserva.Estado = ReglasReservas.Pendiente;
        reserva.Id_Usuarios = usuario;
        reserva.FechaAtencion = null;
        db.Reservas.Add(reserva);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return reserva;
        }
        catch (DbUpdateException ex) when (EsSolapeReserva(ex))
        {
            throw new ReglaNegocioException("Ese sector ya está reservado en esa hora.");
        }
    }

    public async Task<Reserva> ActualizarReservaAsync(int id, Reserva entrada, CancellationToken ct)
    {
        entrada.Fecha = ServicioOperativo.NormalizarFecha(entrada.Fecha);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ExpirarReservasAsync(ct);
        var reserva = await db.Reservas.FirstOrDefaultAsync(x => x.Id_Reservas == id, ct) ?? throw new ReglaNegocioException("Reserva no encontrada.");
        if (reserva.Estado != ReglasReservas.Pendiente) throw new ReglaNegocioException("Solo se puede modificar una reserva pendiente.");
        await ValidarDatosReservaAsync(entrada, ct);
        await AsegurarHuecoReservaAsync(entrada.Sector, entrada.Fecha, id, ct);
        reserva.Id_Personas = entrada.Id_Personas;
        reserva.Id_Vehiculos = entrada.Id_Vehiculos;
        reserva.Sector = entrada.Sector;
        reserva.Id_Fosas = entrada.Id_Fosas;
        reserva.Fecha = entrada.Fecha;
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return reserva;
        }
        catch (DbUpdateException ex) when (EsSolapeReserva(ex))
        {
            throw new ReglaNegocioException("Ese sector ya está reservado en esa hora.");
        }
    }

    public async Task<Reserva> MarcarReservaAtendidaAsync(int id, CancellationToken ct)
    {
        // La ausencia se guarda antes de rechazar, así el sector queda libre aunque esta acción falle.
        await ExpirarReservasAsync(ct);
        var reserva = await db.Reservas.FirstOrDefaultAsync(x => x.Id_Reservas == id, ct) ?? throw new ReglaNegocioException("Reserva no encontrada.");
        var ahora = ServicioOperativo.Ahora();
        ReglasReservas.ValidarMarcaAtendida(reserva.Estado, reserva.Fecha, ahora);
        reserva.Estado = ReglasReservas.Atendida;
        reserva.FechaAtencion = ahora;
        await db.SaveChangesAsync(ct);
        return reserva;
    }

    private async Task ExpirarReservasAsync(CancellationToken ct)
    {
        var ahora = ServicioOperativo.Ahora();
        var pendientes = await db.Reservas.Where(x => x.Estado == ReglasReservas.Pendiente).ToListAsync(ct);
        var cambio = false;
        foreach (var reserva in pendientes.Where(x => ReglasReservas.DebeMarcarNoSePresento(x.Estado, x.Fecha, ahora)))
        {
            reserva.Estado = ReglasReservas.NoSePresento;
            cambio = true;
        }
        if (cambio) await db.SaveChangesAsync(ct);
    }

    private async Task AsignarFosaAsync(Lavado lavado, CancellationToken ct)
    {
        var fosa = await ExigirFosaActivaAsync(lavado.Id_Fosas, lavado.Sector, ct);
        lavado.Id_Fosas = fosa.Id_Fosas;
        lavado.Sector = fosa.Numero;
    }

    private async Task AsignarFosaAsync(Reserva reserva, CancellationToken ct)
    {
        var fosa = await ExigirFosaActivaAsync(reserva.Id_Fosas, reserva.Sector, ct);
        reserva.Id_Fosas = fosa.Id_Fosas;
        reserva.Sector = fosa.Numero;
    }

    private async Task<Fosa> ExigirFosaActivaAsync(int idFosa, int sector, CancellationToken ct)
    {
        var fosa = idFosa > 0
            ? await db.Fosas.FirstOrDefaultAsync(f => f.Id_Fosas == idFosa, ct)
            : await db.Fosas.FirstOrDefaultAsync(f => f.Numero == sector, ct);
        if (fosa is null) throw new ReglaNegocioException("Seleccioná una fosa.");
        if (!fosa.Activa) throw new ReglaNegocioException("Esa fosa está desactivada.");
        return fosa;
    }

    private async Task ValidarDatosReservaAsync(Reserva reserva, CancellationToken ct)
    {
        if (reserva.Fecha < ServicioOperativo.Ahora()) throw new ReglaNegocioException("No se puede reservar una fecha u hora que ya pasó.");
        await AsignarFosaAsync(reserva, ct);
        var clienteOk = await db.Personas.AnyAsync(p => p.Id_Personas == reserva.Id_Personas && p.Activo && p.Tipos.Any(t => t.Descripcion == "Cliente"), ct);
        if (!clienteOk) throw new ReglaNegocioException("Seleccioná un cliente activo.");
        var vehiculo = await db.Vehiculos.FirstOrDefaultAsync(v => v.Id_Vehiculos == reserva.Id_Vehiculos && v.Activo, ct)
            ?? throw new ReglaNegocioException("Seleccioná un vehículo registrado y activo.");
        if (vehiculo.Id_Personas != reserva.Id_Personas) throw new ReglaNegocioException("El vehículo no pertenece a ese cliente.");
    }

    private async Task AsegurarHuecoReservaAsync(int sector, DateTime inicio, int? idReservaExcluida, CancellationToken ct)
    {
        var lavados = await db.Lavados.AsNoTracking()
            .Where(x => x.Estado == "Registrado" && x.Sector == sector)
            .Select(x => x.Fecha)
            .ToListAsync(ct);
        if (lavados.Any(fecha => ReglasReservas.SeSolapan(inicio, fecha)))
            throw new ReglaNegocioException("Ese sector está ocupado por un lavado en esa hora.");
        var reservas = await db.Reservas.Where(x => x.Sector == sector && (idReservaExcluida == null || x.Id_Reservas != idReservaExcluida)).ToListAsync(ct);
        var ahora = ServicioOperativo.Ahora();
        if (reservas.Any(x => ReglasReservas.OcupaSector(x.Estado, x.Fecha, ahora) && ReglasReservas.SeSolapan(inicio, x.Fecha)))
            throw new ReglaNegocioException("Ese sector ya está reservado en esa hora.");
    }

    private async Task AsegurarSectorLibreAsync(int sector, DateTime inicio, int? idLavadoExcluido, int? idReservaVinculada, int idVehiculo, CancellationToken ct)
    {
        await ExpirarReservasAsync(ct);
        var lavados = await db.Lavados.AsNoTracking()
            .Where(x => x.Estado == "Registrado" && x.Sector == sector && (idLavadoExcluido == null || x.Id_Lavados != idLavadoExcluido))
            .Select(x => x.Fecha)
            .ToListAsync(ct);
        if (lavados.Any(fecha => ReglasReservas.SeSolapan(inicio, fecha)))
            throw new ReglaNegocioException("Ese sector ya está ocupado en ese horario.");
        var delVehiculo = await db.Lavados.AsNoTracking()
            .Where(x => x.Estado == "Registrado" && x.Id_Vehiculos == idVehiculo && (idLavadoExcluido == null || x.Id_Lavados != idLavadoExcluido))
            .Select(x => x.Fecha)
            .ToListAsync(ct);
        if (delVehiculo.Any(fecha => ReglasReservas.SeSolapan(inicio, fecha)))
            throw new ReglaNegocioException("Ese vehículo ya tiene un lavado activo en ese horario.");

        if (idReservaVinculada is int idVinculo)
        {
            var vinculada = await db.Reservas.FirstOrDefaultAsync(x => x.Id_Reservas == idVinculo, ct) ?? throw new ReglaNegocioException("La reserva vinculada no existe.");
            if (vinculada.Estado != ReglasReservas.Atendida) throw new ReglaNegocioException("El lavado solo puede usar una reserva atendida.");
            if (vinculada.Sector != sector || vinculada.Id_Vehiculos != idVehiculo || !ReglasReservas.SeSolapan(inicio, vinculada.Fecha))
                throw new ReglaNegocioException("La reserva no cubre ese sector, vehículo y horario.");
            var yaTieneLavado = await db.Lavados.AnyAsync(x => x.Id_Reservas == idVinculo && x.Estado != "Cancelado" && x.Id_Lavados != idLavadoExcluido, ct);
            if (yaTieneLavado) throw new ReglaNegocioException("Esa reserva ya tiene un lavado.");
        }

        var ahora = ServicioOperativo.Ahora();
        var reservas = await db.Reservas.Where(x => x.Sector == sector && x.Id_Reservas != idReservaVinculada).ToListAsync(ct);
        if (reservas.Any(x => ReglasReservas.OcupaSector(x.Estado, x.Fecha, ahora) && ReglasReservas.SeSolapan(inicio, x.Fecha)))
            throw new ReglaNegocioException("Ese sector ya está reservado en esa hora.");
    }

    private static bool EsSolapeReserva(DbUpdateException ex)
    {
        var texto = ex.InnerException?.Message ?? ex.Message;
        return texto.Contains("reservas_sin_solape", StringComparison.OrdinalIgnoreCase)
            || texto.Contains("23P01", StringComparison.OrdinalIgnoreCase)
            || texto.Contains("exclusion", StringComparison.OrdinalIgnoreCase);
    }
}
