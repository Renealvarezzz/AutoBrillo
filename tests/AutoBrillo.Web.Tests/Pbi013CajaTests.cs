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

public class Pbi013CajaTests
{
    [Fact]
    public void El_saldo_parte_del_inicial_y_el_efectivo_incluye_ese_monto()
    {
        var movimientos = new (string Tipo, string Medio, decimal Importe)[] { ("Ingreso", "Débito", 50000m), ("Egreso", "Efectivo", 20000m) };
        var total = ReglasNegocio.CalcularSaldoCaja(100000m, movimientos.Select(x => (x.Tipo, x.Importe)));
        var medios = ReglasNegocio.CalcularSaldoPorMedio(100000m, movimientos);

        Assert.Equal(130000m, total);
        Assert.Equal(80000m, medios.Single(x => x.Medio == "Efectivo").Saldo);
        Assert.Equal(50000m, medios.Single(x => x.Medio == "Débito").Saldo);
        Assert.Equal(0m, medios.Single(x => x.Medio == "Crédito").Saldo);
        Assert.Equal(total, medios.Sum(x => x.Saldo));
    }

    [Fact]
    public async Task Solo_hay_una_caja_abierta_y_el_cierre_guarda_el_saldo()
    {
        await using var ambito = await Ambito.CrearAsync();
        var caja = await ambito.Sprint.AbrirCajaAsync(100000m, ambito.UsuarioId, CancellationToken.None);
        Assert.Equal("Abierta", caja.Estado);
        Assert.True(caja.FechaApertura > DateTime.MinValue);
        Assert.Equal(ambito.UsuarioId, caja.Id_Usuarios_Apertura);

        var repetida = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.AbrirCajaAsync(1m, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("abierta", repetida.Message);

        await ambito.Sprint.RegistrarMovimientoCajaAsync("Egreso", "Pago de delivery", 20000m, "Efectivo", ambito.UsuarioId, CancellationToken.None);
        var cerrada = await ambito.Sprint.CerrarCajaAsync(ambito.UsuarioId, CancellationToken.None);
        Assert.Equal("Cerrada", cerrada.Estado);
        Assert.Equal(80000m, cerrada.SaldoCierre);
        Assert.Equal(ambito.UsuarioId, cerrada.Id_Usuarios_Cierre);
        Assert.NotNull(cerrada.FechaCierre);

        var rechazo = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarMovimientoCajaAsync("Ingreso", "Llegó tarde", 1000m, "Efectivo", ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("abierta", rechazo.Message);
        var otra = await ambito.Sprint.AbrirCajaAsync(0m, ambito.UsuarioId, CancellationToken.None);
        Assert.Equal("Abierta", otra.Estado);
    }

    [Fact]
    public async Task Un_egreso_no_puede_dejar_el_medio_en_negativo()
    {
        await using var ambito = await Ambito.CrearAsync();
        await ambito.Sprint.AbrirCajaAsync(100000m, ambito.UsuarioId, CancellationToken.None);
        var rechazo = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarMovimientoCajaAsync("Egreso", "Retiro de más", 100001m, "Efectivo", ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("Efectivo", rechazo.Message);
        var sinDebito = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarMovimientoCajaAsync("Egreso", "Débito inexistente", 1m, "Débito", ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("Débito", sinDebito.Message);
        Assert.Empty(await ambito.Db.CajasMovimientos.ToListAsync());
    }

    [Fact]
    public async Task El_cobro_al_contado_y_el_pago_a_credito_entran_en_la_caja()
    {
        await using var ambito = await Ambito.CrearAsync();
        var lavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 5, 4, 9, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        var contado = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(lavado.Id_Lavados, "Contado"), ambito.UsuarioId, CancellationToken.None);
        var sinCaja = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarCobroAsync(contado.Id_Ventas, "Débito", 10000m, ambito.UsuarioId, true, CancellationToken.None));
        Assert.Contains("caja abierta", sinCaja.Message);
        Assert.Empty(await ambito.Db.Cobros.ToListAsync());

        await ambito.Sprint.AbrirCajaAsync(50000m, ambito.UsuarioId, CancellationToken.None);
        var supervisor = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarCobroAsync(contado.Id_Ventas, "Débito", 10000m, ambito.UsuarioId, false, CancellationToken.None));
        Assert.Contains("contado", supervisor.Message);

        await ambito.Sprint.RegistrarCobroAsync(contado.Id_Ventas, "Débito", 10000m, ambito.UsuarioId, true, CancellationToken.None);
        var ingreso = await ambito.Db.CajasMovimientos.SingleAsync();
        Assert.Equal("Ingreso", ingreso.Tipo);
        Assert.Equal("Débito", ingreso.MedioPago);
        Assert.Equal(10000m, ingreso.Importe);
        Assert.Equal(ambito.UsuarioId, ingreso.Id_Usuarios);

        var creditoLavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 5, 4, 11, 0, 0), 2), ambito.UsuarioId, CancellationToken.None);
        var credito = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(creditoLavado.Id_Lavados, "Crédito"), ambito.UsuarioId, CancellationToken.None);
        var sinPermiso = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarCobroAsync(credito.Id_Ventas, "Efectivo", 5000m, ambito.UsuarioId, false, CancellationToken.None));
        Assert.Contains("pago", sinPermiso.Message);
        await ambito.Sprint.RegistrarCobroAsync(credito.Id_Ventas, "Efectivo", 5000m, ambito.UsuarioId, true, CancellationToken.None);
        Assert.Equal(2, await ambito.Db.CajasMovimientos.CountAsync());

        var estado = await ambito.Sprint.ObtenerEstadoCajaAsync(CancellationToken.None);
        Assert.Equal(65000m, estado.Saldo);
        Assert.Equal(55000m, estado.SaldosPorMedio.Single(x => x.Medio == "Efectivo").Saldo);
        Assert.Equal(10000m, estado.SaldosPorMedio.Single(x => x.Medio == "Débito").Saldo);
    }

    [Fact]
    public async Task Anular_una_venta_cobrada_compensa_si_la_caja_sigue_abierta()
    {
        await using var ambito = await Ambito.CrearAsync();
        await ambito.Sprint.AbrirCajaAsync(100000m, ambito.UsuarioId, CancellationToken.None);
        var lavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 5, 5, 9, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        var venta = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(lavado.Id_Lavados, "Contado"), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarCobroAsync(venta.Id_Ventas, "Efectivo", venta.Total, ambito.UsuarioId, true, CancellationToken.None);

        await ambito.Sprint.AnularVentaAsync(venta.Id_Ventas, "el cliente se arrepintió", ambito.UsuarioId, CancellationToken.None);

        Assert.Equal("Anulada", (await ambito.Db.Ventas.SingleAsync()).Estado);
        var egreso = await ambito.Db.CajasMovimientos.SingleAsync(x => x.Tipo == "Egreso");
        Assert.Equal(venta.Total, egreso.Importe);
        Assert.Equal("Efectivo", egreso.MedioPago);
        var estado = await ambito.Sprint.ObtenerEstadoCajaAsync(CancellationToken.None);
        Assert.Equal(100000m, estado.Saldo);
    }

    [Fact]
    public async Task Anular_se_rechaza_si_la_caja_del_cobro_esta_cerrada()
    {
        await using var ambito = await Ambito.CrearAsync();
        await ambito.Sprint.AbrirCajaAsync(100000m, ambito.UsuarioId, CancellationToken.None);
        var lavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 5, 6, 9, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        var venta = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(lavado.Id_Lavados, "Contado"), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarCobroAsync(venta.Id_Ventas, "Crédito", venta.Total, ambito.UsuarioId, true, CancellationToken.None);
        await ambito.Sprint.CerrarCajaAsync(ambito.UsuarioId, CancellationToken.None);

        var error = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.AnularVentaAsync(venta.Id_Ventas, "caja ya cerrada", ambito.UsuarioId, CancellationToken.None));

        Assert.Contains("caja cerrada", error.Message);
        Assert.Equal("Registrada", (await ambito.Db.Ventas.AsNoTracking().SingleAsync()).Estado);
        Assert.DoesNotContain(await ambito.Db.CajasMovimientos.AsNoTracking().ToListAsync(), x => x.Tipo == "Egreso");
    }

    [Fact]
    public void La_caja_queda_en_administrador_y_caja_y_las_tablas_tienen_RLS()
    {
        var roles = typeof(CajaController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Roles;
        Assert.Equal("Administrador,Caja", roles);
        Assert.Equal(RolesAutoBrillo.AdministracionCaja, roles);
        Assert.DoesNotContain("Supervisor", roles!.Split(','));
        Assert.DoesNotContain("Funcionario", roles.Split(','));

        var sql = File.ReadAllText(Path.Combine(Raiz(), "supabase", "migrations", "20261202100000_crear_cajas.sql"));
        Assert.Contains("alter table public.cajas enable row level security;", sql);
        Assert.Contains("alter table public.cajas_movimientos enable row level security;", sql);
        Assert.Contains("ux_cajas_abierta", sql);

        var raiz = Raiz();
        var pagina = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Caja.razor"));
        var ventas = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Ventas.razor"));
        var menu = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor"));
        Assert.Contains("Saldo por medio de pago", pagina);
        Assert.Contains("Medio", pagina);
        Assert.Contains("btn btn-primary", pagina);
        Assert.Contains("El cobro al contado lo registra Caja", ventas);
        Assert.Contains("puedeCobrarContado", ventas);
        Assert.Contains("esCaja", menu);
        Assert.Contains("href=\"caja\"", menu);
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
        public int UsuarioId { get; private set; }
        private int VehiculoId { get; set; }
        private int ServicioId { get; set; }
        private int AdicionalId { get; set; }
        private int ShampooId { get; set; }
        private int FuncionarioId { get; set; }
        private int ClienteId { get; set; }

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

        public Lavado NuevoLavado(DateTime fecha, int sector) => new()
        {
            Id_Vehiculos = VehiculoId,
            Sector = sector,
            Fecha = fecha,
            Servicios = [new LavadoServicio { Id_Productos = ServicioId }, new LavadoServicio { Id_Productos = AdicionalId, EsAdicional = true }],
            Participantes = [new LavadoParticipante { Id_Personas = FuncionarioId }]
        };

        public Venta NuevaVenta(int idLavado, string condicion) => new()
        {
            Id_Lavados = idLavado,
            Id_Personas = condicion == "Crédito" ? ClienteId : null,
            Condicion = condicion,
            Detalles =
            [
                new VentaDetalle { Id_Productos = ServicioId, Cantidad = 1 },
                new VentaDetalle { Id_Productos = AdicionalId, Cantidad = 1 },
                new VentaDetalle { Id_Productos = ShampooId, Cantidad = 1 }
            ]
        };

        private async Task SembrarAsync()
        {
            var usuario = new Usuario { Nombre = "caja", Password = "x", Activo = true };
            var cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, LimiteCredito = 500000m, Tipos = [new TipoPersona { Descripcion = "Cliente" }] };
            var funcionario = new Persona { Nombre = "Luis", Documento = "2", Activo = true, Tipos = [new TipoPersona { Descripcion = "Funcionario" }] };
            var servicio = new Producto { Descripcion = "Lavado completo", PrecioDeVenta = 40000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Servicio" }] };
            var adicional = new Producto { Descripcion = "Cera", PrecioDeVenta = 10000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Adicional" }] };
            var shampoo = new Producto { Descripcion = "Shampoo", PrecioDeVenta = 8000, PrecioDeCosto = 3000, StockActual = 20, Activo = true, Tipos = [new TipoProducto { Descripcion = "Producto" }] };
            var tipoAuto = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, cliente, funcionario, servicio, adicional, shampoo, tipoAuto);
            await Db.SaveChangesAsync();
            var vehiculo = new Vehiculo { Patente = "XYZ999", Id_Personas = cliente.Id_Personas, Id_Tipos_Vehiculos = tipoAuto.Id_Tipos_Vehiculos, Activo = true };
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
