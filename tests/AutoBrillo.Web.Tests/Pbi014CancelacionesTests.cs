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

public class Pbi014CancelacionesTests
{
    [Fact]
    public async Task Anular_un_movimiento_manual_lo_marca_y_lo_saca_del_saldo()
    {
        await using var ambito = await Ambito.CrearAsync();
        await ambito.Sprint.AbrirCajaAsync(100000m, ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarMovimientoCajaAsync("Ingreso", "Aporte del dueño", 5000m, "Efectivo", ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarMovimientoCajaAsync("Egreso", "Pago de delivery", 20000m, "Efectivo", ambito.UsuarioId, CancellationToken.None);
        var ingreso = await ambito.Db.CajasMovimientos.SingleAsync(m => m.Tipo == "Ingreso");

        await ambito.Sprint.AnularMovimientoCajaAsync(ingreso.Id_Cajas_Movimientos, "se cargó de más", ambito.UsuarioId, CancellationToken.None);

        var anulado = await ambito.Db.CajasMovimientos.SingleAsync(m => m.Id_Cajas_Movimientos == ingreso.Id_Cajas_Movimientos);
        Assert.Equal("Anulado", anulado.Estado);
        Assert.Equal("se cargó de más", anulado.MotivoAnulacion);
        Assert.Equal(ambito.UsuarioId, anulado.Id_Usuarios_Anulacion);
        Assert.NotNull(anulado.FechaAnulacion);
        Assert.Equal(2, await ambito.Db.CajasMovimientos.CountAsync());
        var estado = await ambito.Sprint.ObtenerEstadoCajaAsync(CancellationToken.None);
        Assert.Equal(80000m, estado.Saldo);
        Assert.Contains(estado.Abierta!.Movimientos, m => m.Estado == "Anulado");

        var repetido = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.AnularMovimientoCajaAsync(ingreso.Id_Cajas_Movimientos, "otra vez", ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("ya estaba anulado", repetido.Message);

        var egreso = await ambito.Db.CajasMovimientos.SingleAsync(m => m.Tipo == "Egreso");
        await ambito.Sprint.AnularMovimientoCajaAsync(egreso.Id_Cajas_Movimientos, "el delivery no se pagó", ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(100000m, (await ambito.Sprint.ObtenerEstadoCajaAsync(CancellationToken.None)).Saldo);

        var cerrada = await ambito.Sprint.CerrarCajaAsync(ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(100000m, cerrada.SaldoCierre);
    }

    [Fact]
    public async Task No_se_anula_con_la_caja_cerrada_ni_un_movimiento_de_cobro()
    {
        await using var ambito = await Ambito.CrearAsync();
        await ambito.Sprint.AbrirCajaAsync(50000m, ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarMovimientoCajaAsync("Ingreso", "Sencillo", 1000m, "Efectivo", ambito.UsuarioId, CancellationToken.None);
        var manual = await ambito.Db.CajasMovimientos.SingleAsync();
        await ambito.Sprint.CerrarCajaAsync(ambito.UsuarioId, CancellationToken.None);
        var cerrada = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.AnularMovimientoCajaAsync(manual.Id_Cajas_Movimientos, "tarde", ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("caja está abierta", cerrada.Message);
        Assert.Equal("Vigente", (await ambito.Db.CajasMovimientos.SingleAsync(m => m.Id_Cajas_Movimientos == manual.Id_Cajas_Movimientos)).Estado);

        await ambito.Sprint.AbrirCajaAsync(0m, ambito.UsuarioId, CancellationToken.None);
        var venta = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Contado"), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarCobroAsync(venta.Id_Ventas, "Efectivo", venta.Total, ambito.UsuarioId, true, CancellationToken.None);
        var cobro = await ambito.Db.CajasMovimientos.SingleAsync(m => m.Id_Cobros != null);
        var automatico = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.AnularMovimientoCajaAsync(cobro.Id_Cajas_Movimientos, "no corresponde", ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("manuales", automatico.Message);
    }

    [Fact]
    public async Task La_vista_reune_las_cuatro_anulaciones_y_filtra_por_tipo_y_fecha()
    {
        await using var ambito = await Ambito.CrearAsync();
        var lavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 7, 1, 9, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.AnularLavadoAsync(lavado.Id_Lavados, "el cliente no llegó", ambito.UsuarioId, CancellationToken.None);
        var venta = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Contado"), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.AnularVentaAsync(venta.Id_Ventas, "se cargó dos veces", ambito.UsuarioId, CancellationToken.None);
        var compra = await ambito.Compras.RegistrarAsync(new Compra
        {
            Id_Personas = ambito.ProveedorId,
            Detalles = [new CompraDetalle { Id_Productos = ambito.ShampooId, Cantidad = 2, PrecioUnitario = 3000 }]
        }, ambito.UsuarioId, CancellationToken.None);
        await ambito.Compras.AnularAsync(compra.Id_Compras, "factura duplicada", ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.AbrirCajaAsync(1000m, ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarMovimientoCajaAsync("Ingreso", "Ajuste de apertura", 500m, "Débito", ambito.UsuarioId, CancellationToken.None);
        var movimiento = await ambito.Db.CajasMovimientos.SingleAsync();
        await ambito.Sprint.AnularMovimientoCajaAsync(movimiento.Id_Cajas_Movimientos, "medio equivocado", ambito.UsuarioId, CancellationToken.None);

        var todas = await ambito.Sprint.ObtenerAnulacionesAsync(null, null, null, CancellationToken.None);
        Assert.Equal(4, todas.Count);
        Assert.All(todas, a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Referencia));
            Assert.Equal("caja", a.Usuario);
            Assert.False(string.IsNullOrWhiteSpace(a.Motivo));
            Assert.True(a.Fecha > DateTime.MinValue);
        });
        Assert.Contains(todas, a => a.Tipo == "Compra" && a.Motivo == "factura duplicada" && a.Referencia == $"Compra #{compra.Id_Compras}");
        Assert.Contains(todas, a => a.Tipo == "Venta" && a.Referencia == $"Venta #{venta.Id_Ventas}");
        Assert.Contains(todas, a => a.Tipo == "Lavado" && a.Referencia == $"Lavado #{lavado.Id_Lavados}");
        Assert.Contains(todas, a => a.Tipo == "Movimiento de caja" && a.Referencia == $"Movimiento #{movimiento.Id_Cajas_Movimientos}");

        var soloLavado = await ambito.Sprint.ObtenerAnulacionesAsync(null, null, "Lavado", CancellationToken.None);
        Assert.Single(soloLavado);
        var cubiertas = await ambito.Sprint.ObtenerAnulacionesAsync(new DateTime(2020, 1, 1), new DateTime(2099, 1, 1), null, CancellationToken.None);
        Assert.Equal(4, cubiertas.Count);
        Assert.Empty(await ambito.Sprint.ObtenerAnulacionesAsync(new DateTime(2099, 1, 1), new DateTime(2099, 1, 2), "Venta", CancellationToken.None));
        var tipo = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.ObtenerAnulacionesAsync(null, null, "Otra", CancellationToken.None));
        Assert.Contains("tipo", tipo.Message);
    }

    [Fact]
    public void Solo_el_administrador_anula_y_consulta_la_vista()
    {
        Assert.Equal(RolesAutoBrillo.Administrador, typeof(CancelacionesController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal(RolesAutoBrillo.Administrador, typeof(CajaController).GetMethod(nameof(CajaController.AnularMovimiento))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        var raiz = Raiz();
        var sql = File.ReadAllText(Path.Combine(raiz, "supabase", "migrations", "20261210180100_anular_movimientos_caja.sql"));
        Assert.Contains("Estado", sql);
        Assert.Contains("MotivoAnulacion", sql);
        Assert.Contains("FechaAnulacion", sql);
        Assert.Contains("Id_Usuarios_Anulacion", sql);
        var caja = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Caja.razor"));
        var vista = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Cancelaciones.razor"));
        var menu = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor"));
        Assert.Contains("aria-label=\"Anular movimiento\"", caja);
        Assert.Contains("btn-outline-danger", caja);
        Assert.Contains("cancelacion-tipo", vista);
        Assert.Contains("Movimiento de caja", vista);
        Assert.Contains("btn btn-primary", vista);
        Assert.Contains("href=\"cancelaciones\"", menu);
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
        public RepositorioCompras Compras { get; }
        public int UsuarioId { get; private set; }
        public int ShampooId { get; private set; }
        public int ProveedorId { get; private set; }
        private int ClienteId { get; set; }
        private int VehiculoId { get; set; }
        private int ServicioId { get; set; }
        private int AdicionalId { get; set; }
        private int FuncionarioId { get; set; }

        private Ambito(SqliteConnection conexion, AutoBrilloDbContext db)
        {
            this.conexion = conexion;
            Db = db;
            var operativo = new ServicioOperativo(db);
            Sprint = new RepositorioSprintTres(db, operativo);
            Compras = new RepositorioCompras(db, operativo);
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

        public Venta VentaProducto(string condicion) => new()
        {
            Condicion = condicion,
            Detalles = [new VentaDetalle { Id_Productos = ShampooId, Cantidad = 1 }]
        };

        public Lavado NuevoLavado(DateTime fecha, int sector) => new()
        {
            Id_Vehiculos = VehiculoId,
            Sector = sector,
            Fecha = fecha,
            Servicios = [new LavadoServicio { Id_Productos = ServicioId }, new LavadoServicio { Id_Productos = AdicionalId, EsAdicional = true }],
            Participantes = [new LavadoParticipante { Id_Personas = FuncionarioId }]
        };

        private async Task SembrarAsync()
        {
            var usuario = new Usuario { Nombre = "caja", Password = "x", Activo = true };
            var cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, LimiteCredito = 500000m, Tipos = [new TipoPersona { Descripcion = "Cliente" }] };
            var proveedor = new Persona { Nombre = "Distribuidora Sur", Documento = "3", Activo = true, Tipos = [new TipoPersona { Descripcion = "Proveedor" }] };
            var funcionario = new Persona { Nombre = "Luis", Documento = "2", Activo = true, Tipos = [new TipoPersona { Descripcion = "Funcionario" }] };
            var servicio = new Producto { Descripcion = "Lavado completo", PrecioDeVenta = 40000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Servicio" }] };
            var adicional = new Producto { Descripcion = "Cera", PrecioDeVenta = 10000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Adicional" }] };
            var shampoo = new Producto { Descripcion = "Shampoo", PrecioDeVenta = 8000, PrecioDeCosto = 3000, StockActual = 20, Activo = true, Tipos = [new TipoProducto { Descripcion = "Producto" }] };
            var tipoAuto = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, cliente, proveedor, funcionario, servicio, adicional, shampoo, tipoAuto);
            await Db.SaveChangesAsync();
            var vehiculo = new Vehiculo { Patente = "ABC123", Id_Personas = cliente.Id_Personas, Id_Tipos_Vehiculos = tipoAuto.Id_Tipos_Vehiculos, Activo = true };
            Db.Vehiculos.Add(vehiculo);
            Db.PreciosServicios.Add(new PrecioServicio
            {
                Id_Productos = servicio.Id_Productos,
                Id_Tipos_Vehiculos = tipoAuto.Id_Tipos_Vehiculos,
                Precio = 45000,
                Vigente = true,
                FechaActualizacion = ServicioOperativo.Ahora(),
                Id_Usuarios = usuario.Id_Usuarios
            });
            await Db.SaveChangesAsync();
            UsuarioId = usuario.Id_Usuarios;
            ClienteId = cliente.Id_Personas;
            ProveedorId = proveedor.Id_Personas;
            FuncionarioId = funcionario.Id_Personas;
            VehiculoId = vehiculo.Id_Vehiculos;
            ServicioId = servicio.Id_Productos;
            AdicionalId = adicional.Id_Productos;
            ShampooId = shampoo.Id_Productos;
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }
}
