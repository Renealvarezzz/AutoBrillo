using System.Diagnostics;
using System.Reflection;
using AutoBrillo.Api.Controllers;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Model.Reglas;
using AutoBrillo.Repository.Datos;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoBrillo.Web.Tests;

public class Pbi016ReportesTests
{
    [Fact]
    public void Las_clases_y_el_resumen_de_caja_coinciden_con_el_calculo_manual()
    {
        Assert.Equal("Entrada", ReglasNegocio.ClasificarMovimientoStock("Entrada", "Compra"));
        Assert.Equal("Entrada", ReglasNegocio.ClasificarMovimientoStock("Entrada", "Anulación lavado"));
        Assert.Equal("Salida", ReglasNegocio.ClasificarMovimientoStock("Salida", "Venta"));
        Assert.Equal("Salida", ReglasNegocio.ClasificarMovimientoStock("Salida", "Anulación compra"));
        Assert.Equal("Consumo", ReglasNegocio.ClasificarMovimientoStock("Salida", "Lavado"));
        Assert.Equal("Consumo", ReglasNegocio.ClasificarMovimientoStock("Salida", "Consumo servicio"));
        Assert.Equal("Ajuste", ReglasNegocio.ClasificarMovimientoStock("Entrada", "Ajuste"));
        Assert.Equal("Ajuste", ReglasNegocio.ClasificarMovimientoStock("Salida", "Consumo interno"));

        var clases = ReglasNegocio.SumarClasesStock(
        [
            ("Entrada", "Compra", 10m),
            ("Entrada", "Anulación lavado", 1m),
            ("Salida", "Venta", 4m),
            ("Salida", "Lavado", 3m),
            ("Entrada", "Ajuste", 2m),
            ("Salida", "Consumo interno", 5m)
        ]);
        Assert.Equal((11m, 4m, 3m, 7m), clases);

        var resumen = ReglasNegocio.ResumirCaja(100000m,
        [
            ("Ingreso", "Efectivo", 5000m, false),
            ("Ingreso", "Débito", 8000m, true),
            ("Egreso", "Efectivo", 2000m, false)
        ]);
        Assert.Equal(103000m, resumen.Saldo);
        Assert.Equal(5000m, resumen.Medios.Single(m => m.Medio == "Efectivo").Ingresos);
        Assert.Equal(2000m, resumen.Medios.Single(m => m.Medio == "Efectivo").Egresos);
        Assert.Equal(0m, resumen.Medios.Single(m => m.Medio == "Débito").Ingresos);
        Assert.Equal(resumen.Saldo, 100000m + resumen.Medios.Sum(m => m.Ingresos) - resumen.Medios.Sum(m => m.Egresos));
    }

    [Fact]
    public async Task El_reporte_de_stock_cuadra_con_los_movimientos_y_omite_lo_que_esta_fuera()
    {
        await using var ambito = await Ambito.CrearAsync();
        var agosto = new DateTime(2026, 8, 1);
        var reloj = Stopwatch.StartNew();
        var reporte = await ambito.Sprint.ObtenerReporteStockAsync(agosto, new DateTime(2026, 8, 31), null, CancellationToken.None);
        reloj.Stop();
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(3));

        var shampoo = Assert.Single(reporte.Productos);
        Assert.Equal("Shampoo", shampoo.Producto);
        Assert.Equal(25m, shampoo.Existencia);
        Assert.Equal(11m, shampoo.Entradas);
        Assert.Equal(4m, shampoo.Salidas);
        Assert.Equal(3m, shampoo.Consumos);
        Assert.Equal(7m, shampoo.Ajustes);
        var faltante = Assert.Single(reporte.Faltantes);
        Assert.Equal(6m, faltante.CantidadFaltante);

        var uno = await ambito.Sprint.ObtenerReporteStockAsync(agosto, new DateTime(2026, 8, 31), ambito.ShampooId, CancellationToken.None);
        Assert.Single(uno.Productos);
        var servicio = await ambito.Sprint.ObtenerReporteStockAsync(null, null, ambito.ServicioId, CancellationToken.None);
        Assert.Empty(servicio.Productos);
        var sinFechas = await ambito.Sprint.ObtenerReporteStockAsync(null, null, ambito.ShampooId, CancellationToken.None);
        Assert.Equal(100m, sinFechas.Productos.Single().Salidas - 4m);
        Assert.Equal(2, sinFechas.Faltantes.Count);
    }

    [Fact]
    public async Task El_reporte_de_caja_excluye_anulados_y_respeta_el_periodo()
    {
        await using var ambito = await Ambito.CrearAsync();
        var reporte = await ambito.Sprint.ObtenerReporteCajaAsync(new DateTime(2026, 8, 1), new DateTime(2026, 8, 31), CancellationToken.None);
        var caja = Assert.Single(reporte.Cajas);
        Assert.Equal(100000m, caja.MontoInicial);
        Assert.Equal(103000m, caja.Saldo);
        Assert.Equal("Abierta", caja.Estado);
        Assert.Null(caja.FechaCierre);
        Assert.Equal(5000m, caja.Medios.Single(m => m.Medio == "Efectivo").Ingresos);
        Assert.Equal(2000m, caja.Medios.Single(m => m.Medio == "Efectivo").Egresos);
        Assert.Equal(0m, caja.Medios.Single(m => m.Medio == "Débito").Ingresos);
        Assert.Equal(5000m, reporte.Totales.Single(m => m.Medio == "Efectivo").Ingresos);
        Assert.Equal(103000m, caja.MontoInicial + reporte.Totales.Sum(m => m.Ingresos) - reporte.Totales.Sum(m => m.Egresos));

        var todas = await ambito.Sprint.ObtenerReporteCajaAsync(null, null, CancellationToken.None);
        Assert.Equal(2, todas.Cajas.Count);
        Assert.Contains(todas.Cajas, c => c.Saldo == 1000m && c.Estado == "Cerrada");
    }

    [Fact]
    public void Los_reportes_tienen_los_roles_acordados_y_no_exportan()
    {
        Assert.Equal(RolesAutoBrillo.ReportesStock, typeof(ReportesController).GetMethod(nameof(ReportesController.Stock))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal(RolesAutoBrillo.AdministracionCaja, typeof(ReportesController).GetMethod(nameof(ReportesController.Caja))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        var raiz = Raiz();
        var stock = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "ReporteStock.razor"));
        var caja = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "ReporteCaja.razor"));
        var menu = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor"));
        Assert.Contains("Faltantes pendientes", stock);
        Assert.Contains("stock-producto", stock);
        Assert.Contains("btn btn-primary", stock);
        Assert.DoesNotContain("Exportar", stock);
        Assert.Contains("Totales por medio de pago", caja);
        Assert.Contains("movimientos anulados", caja);
        Assert.DoesNotContain("Exportar", caja);
        Assert.Contains("href=\"reporte-stock\"", menu);
        Assert.Contains("href=\"reporte-caja\"", menu);
        Assert.Contains("esSupervisor", menu);
    }

    private static string Raiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "AutoBrillo.slnx"))) carpeta = carpeta.Parent;
        return carpeta!.FullName;
    }

    private sealed class Ambito : IAsyncDisposable
    {
        private readonly SqliteConnection conexion;
        public AutoBrilloDbContext Db { get; }
        public RepositorioSprintTres Sprint { get; }
        public int ShampooId { get; private set; }
        public int ServicioId { get; private set; }

        private Ambito(SqliteConnection conexion, AutoBrilloDbContext db)
        {
            this.conexion = conexion;
            Db = db;
            Sprint = new RepositorioSprintTres(db, new ServicioOperativo(db));
        }

        public static async Task<Ambito> CrearAsync()
        {
            var conexion = new SqliteConnection("Data Source=:memory:");
            await conexion.OpenAsync();
            var db = new AutoBrilloDbContext(new DbContextOptionsBuilder<AutoBrilloDbContext>().UseSqlite(conexion).Options);
            db.Database.EnsureCreated();
            var ambito = new Ambito(conexion, db);
            await ambito.SembrarAsync();
            return ambito;
        }

        private async Task SembrarAsync()
        {
            var usuario = new Usuario { Nombre = "ana", Password = "x", Activo = true };
            var cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, Tipos = [new TipoPersona { Descripcion = "Cliente" }] };
            var shampoo = new Producto { Descripcion = "Shampoo", PrecioDeVenta = 8000, StockActual = 25, Activo = true, Tipos = [new TipoProducto { Descripcion = "Producto" }] };
            var servicio = new Producto { Descripcion = "Lavado", PrecioDeVenta = 40000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Servicio" }] };
            var tipo = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, cliente, shampoo, servicio, tipo);
            await Db.SaveChangesAsync();
            var vehiculo = new Vehiculo { Patente = "AAA111", Id_Personas = cliente.Id_Personas, Id_Tipos_Vehiculos = tipo.Id_Tipos_Vehiculos, Activo = true };
            var lavado = new Lavado { Id_Vehiculos = 0, Sector = 1, Id_Fosas = 1, Fecha = new DateTime(2026, 8, 3, 9, 0, 0), Estado = "Terminado", Id_Usuarios = usuario.Id_Usuarios };
            Db.Vehiculos.Add(vehiculo);
            await Db.SaveChangesAsync();
            lavado.Id_Vehiculos = vehiculo.Id_Vehiculos;
            Db.Lavados.Add(lavado);
            await Db.SaveChangesAsync();

            void Movimiento(DateTime fecha, string tipoMovimiento, string origen, decimal cantidad) =>
                Db.MovimientosStock.Add(new MovimientoStock
                {
                    Id_Productos = shampoo.Id_Productos,
                    Fecha = fecha,
                    Tipo = tipoMovimiento,
                    Origen = origen,
                    Cantidad = cantidad,
                    StockResultante = 25,
                    Id_Usuarios = usuario.Id_Usuarios
                });

            Movimiento(new DateTime(2026, 8, 2, 10, 0, 0), "Entrada", "Compra", 10);
            Movimiento(new DateTime(2026, 8, 2, 11, 0, 0), "Entrada", "Anulación lavado", 1);
            Movimiento(new DateTime(2026, 8, 2, 12, 0, 0), "Salida", "Venta", 4);
            Movimiento(new DateTime(2026, 8, 2, 13, 0, 0), "Salida", "Lavado", 3);
            Movimiento(new DateTime(2026, 8, 2, 14, 0, 0), "Entrada", "Ajuste", 2);
            Movimiento(new DateTime(2026, 8, 2, 15, 0, 0), "Salida", "Consumo interno", 5);
            Movimiento(new DateTime(2025, 1, 1, 10, 0, 0), "Salida", "Venta", 100);

            Db.FaltantesStock.Add(new FaltanteStock
            {
                Id_Productos = shampoo.Id_Productos,
                Id_Lavados = lavado.Id_Lavados,
                CantidadPedida = 6,
                CantidadDescontada = 0,
                CantidadFaltante = 6,
                Fecha = new DateTime(2026, 8, 3, 12, 0, 0),
                Id_Usuarios = usuario.Id_Usuarios,
                Estado = "Pendiente"
            });
            Db.FaltantesStock.Add(new FaltanteStock
            {
                Id_Productos = shampoo.Id_Productos,
                Id_Lavados = lavado.Id_Lavados,
                CantidadPedida = 9,
                CantidadDescontada = 0,
                CantidadFaltante = 9,
                Fecha = new DateTime(2025, 3, 1, 12, 0, 0),
                Id_Usuarios = usuario.Id_Usuarios,
                Estado = "Pendiente"
            });
            Db.FaltantesStock.Add(new FaltanteStock
            {
                Id_Productos = shampoo.Id_Productos,
                Id_Lavados = lavado.Id_Lavados,
                CantidadPedida = 1,
                CantidadDescontada = 0,
                CantidadFaltante = 1,
                Fecha = new DateTime(2026, 8, 4, 12, 0, 0),
                Id_Usuarios = usuario.Id_Usuarios,
                Estado = "Anulado"
            });

            var abierta = new Caja
            {
                MontoInicial = 100000m,
                FechaApertura = new DateTime(2026, 8, 2, 8, 0, 0),
                Id_Usuarios_Apertura = usuario.Id_Usuarios,
                Estado = "Abierta"
            };
            var cerrada = new Caja
            {
                MontoInicial = 1000m,
                FechaApertura = new DateTime(2025, 1, 1, 8, 0, 0),
                FechaCierre = new DateTime(2025, 1, 1, 18, 0, 0),
                SaldoCierre = 1000m,
                Id_Usuarios_Apertura = usuario.Id_Usuarios,
                Id_Usuarios_Cierre = usuario.Id_Usuarios,
                Estado = "Cerrada"
            };
            Db.Cajas.AddRange(abierta, cerrada);
            await Db.SaveChangesAsync();
            Db.CajasMovimientos.AddRange(
                new CajaMovimiento { Id_Cajas = abierta.Id_Cajas, Fecha = abierta.FechaApertura, Tipo = "Ingreso", Concepto = "Cobro", Importe = 5000, MedioPago = "Efectivo", Id_Usuarios = usuario.Id_Usuarios, Estado = "Vigente" },
                new CajaMovimiento { Id_Cajas = abierta.Id_Cajas, Fecha = abierta.FechaApertura, Tipo = "Ingreso", Concepto = "Anulado", Importe = 8000, MedioPago = "Débito", Id_Usuarios = usuario.Id_Usuarios, Estado = "Anulado", FechaAnulacion = abierta.FechaApertura, Id_Usuarios_Anulacion = usuario.Id_Usuarios, MotivoAnulacion = "error de carga" },
                new CajaMovimiento { Id_Cajas = abierta.Id_Cajas, Fecha = abierta.FechaApertura, Tipo = "Egreso", Concepto = "Retiro", Importe = 2000, MedioPago = "Efectivo", Id_Usuarios = usuario.Id_Usuarios, Estado = "Vigente" });
            await Db.SaveChangesAsync();
            ShampooId = shampoo.Id_Productos;
            ServicioId = servicio.Id_Productos;
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }
}
