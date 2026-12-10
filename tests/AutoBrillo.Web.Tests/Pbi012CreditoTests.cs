using AutoBrillo.Api.Controllers;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Model.Reglas;
using AutoBrillo.Repository.Datos;
using AutoBrillo.Repository.Repositorios;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoBrillo.Web.Tests;

public class Pbi012CreditoTests
{
    [Fact]
    public void El_limite_vacio_o_cero_no_habilita_credito_y_el_disponible_resta_la_deuda()
    {
        ReglasNegocio.ValidarLimiteCredito(null);
        ReglasNegocio.ValidarLimiteCredito(0);
        ReglasNegocio.ValidarLimiteCredito(150000);
        Assert.False(ReglasNegocio.CreditoHabilitado(null));
        Assert.False(ReglasNegocio.CreditoHabilitado(0));
        Assert.True(ReglasNegocio.CreditoHabilitado(150000));
        Assert.Throws<ReglaNegocioException>(() => ReglasNegocio.ValidarLimiteCredito(-1));
        Assert.Throws<ReglaNegocioException>(() => ReglasNegocio.ValidarLimiteCredito(10.5m));

        var ventas = new (string, string, decimal, decimal)[]
        {
            ("Crédito", "Registrada", 100000m, 40000m),
            ("Crédito", "Anulada", 90000m, 0m),
            ("Contado", "Registrada", 50000m, 0m)
        };
        Assert.Equal(60000m, ReglasNegocio.DeudaPendiente(ventas));
        Assert.Equal(90000m, ReglasNegocio.CreditoDisponible(150000m, 60000m));
        Assert.Equal(0m, ReglasNegocio.CreditoDisponible(null, 0m));
        Assert.Throws<ReglaNegocioException>(() => ReglasNegocio.ValidarVentaACredito(false, 150000m, 0m, 1000m));
        Assert.Throws<ReglaNegocioException>(() => ReglasNegocio.ValidarVentaACredito(true, 0m, 0m, 1000m));
        Assert.Throws<ReglaNegocioException>(() => ReglasNegocio.ValidarVentaACredito(true, 150000m, 60000m, 100000m));
        ReglasNegocio.ValidarVentaACredito(true, 150000m, 60000m, 90000m);
    }

    [Fact]
    public async Task La_venta_a_credito_exige_cliente_activo_con_limite_y_guarda_ese_cliente()
    {
        await using var ambito = await Ambito.CrearAsync();
        var sinCliente = new Venta { Condicion = "Crédito", Detalles = [new VentaDetalle { Id_Productos = ambito.ShampooId, Cantidad = 1 }] };
        var rechazoCliente = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarVentaAsync(sinCliente, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("cliente", rechazoCliente.Message);

        ambito.Cliente.LimiteCredito = null;
        await ambito.Db.SaveChangesAsync();
        var sinLimite = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("no tiene crédito", sinLimite.Message);

        ambito.Cliente.LimiteCredito = 0;
        await ambito.Db.SaveChangesAsync();
        var limiteCero = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("no tiene crédito", limiteCero.Message);

        ambito.Cliente.Activo = false;
        ambito.Cliente.LimiteCredito = 100000m;
        await ambito.Db.SaveChangesAsync();
        var inactivo = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("activo", inactivo.Message);

        ambito.Cliente.Activo = true;
        ambito.Cliente.LimiteCredito = 7000m;
        await ambito.Db.SaveChangesAsync();
        var exceso = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("supera", exceso.Message);
        Assert.Empty(await ambito.Db.Ventas.ToListAsync());

        ambito.Cliente.LimiteCredito = 8000m;
        await ambito.Db.SaveChangesAsync();
        var venta = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(ambito.Cliente.Id_Personas, venta.Id_Personas);
        Assert.Equal(8000m, venta.Total);

        var lavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 6, 2, 9, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        ambito.Cliente.LimiteCredito = 8000m;
        await ambito.Db.SaveChangesAsync();
        var lavadoDeMas = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarVentaAsync(ambito.VentaLavado(lavado.Id_Lavados, "Crédito"), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("supera", lavadoDeMas.Message);

        ambito.Cliente.LimiteCredito = 8000m + 63000m;
        await ambito.Db.SaveChangesAsync();
        var deLavado = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaLavado(lavado.Id_Lavados, "Crédito"), ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(ambito.Cliente.Id_Personas, deLavado.Id_Personas);
        Assert.Equal("Crédito", deLavado.Condicion);
    }

    [Fact]
    public async Task La_deuda_y_el_disponible_coinciden_con_el_calculo_y_la_anulada_no_cuenta()
    {
        await using var ambito = await Ambito.CrearAsync();
        ambito.Cliente.LimiteCredito = 100000m;
        await ambito.Db.SaveChangesAsync();
        var primera = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None);
        var segundaLavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 6, 3, 10, 0, 0), 2), ambito.UsuarioId, CancellationToken.None);
        var segunda = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaLavado(segundaLavado.Id_Lavados, "Crédito"), ambito.UsuarioId, CancellationToken.None);

        await ambito.Sprint.AbrirCajaAsync(0m, ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarPagoCuentaAsync(primera.Id_Ventas, "Efectivo", 3000m, ambito.UsuarioId, CancellationToken.None);
        var antes = await ambito.Sprint.ObtenerCuentasPorCobrarAsync(ambito.Cliente.Id_Personas, false, CancellationToken.None);
        var deudaEsperada = (primera.Total - 3000m) + segunda.Total;
        Assert.Equal(deudaEsperada, antes.Clientes.Single().Deuda);
        Assert.Equal(100000m - deudaEsperada, antes.Clientes.Single().Disponible);
        Assert.Equal(primera.Total - 3000m, antes.Ventas.Single(v => v.Id_Ventas == primera.Id_Ventas).Saldo);

        await ambito.Sprint.AnularVentaAsync(segunda.Id_Ventas, "el cliente canceló el lavado", ambito.UsuarioId, CancellationToken.None);
        var despues = await ambito.Sprint.ObtenerCuentasPorCobrarAsync(null, true, CancellationToken.None);
        Assert.Equal(primera.Total - 3000m, despues.Clientes.Single(c => c.Id_Personas == ambito.Cliente.Id_Personas).Deuda);
        Assert.DoesNotContain(despues.Ventas, v => v.Id_Ventas == segunda.Id_Ventas);
        var historial = await ambito.Sprint.ObtenerCuentasPorCobrarAsync(null, false, CancellationToken.None);
        Assert.Contains(historial.Ventas, v => v.Id_Ventas == segunda.Id_Ventas && v.Saldo == 0 && v.Estado == "Anulada");
    }

    [Fact]
    public async Task Los_pagos_parciales_entran_a_la_caja_y_no_superan_el_saldo()
    {
        await using var ambito = await Ambito.CrearAsync();
        var venta = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Crédito"), ambito.UsuarioId, CancellationToken.None);
        var sinCaja = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarPagoCuentaAsync(venta.Id_Ventas, "Débito", 2000m, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("caja abierta", sinCaja.Message);
        Assert.Empty(await ambito.Db.Cobros.ToListAsync());

        await ambito.Sprint.AbrirCajaAsync(10000m, ambito.UsuarioId, CancellationToken.None);
        var supervisor = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarCobroAsync(venta.Id_Ventas, "Débito", 2000m, ambito.UsuarioId, false, CancellationToken.None));
        Assert.Contains("pago", supervisor.Message);

        await ambito.Sprint.RegistrarPagoCuentaAsync(venta.Id_Ventas, "Débito", 3000m, ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarPagoCuentaAsync(venta.Id_Ventas, "Crédito", 2000m, ambito.UsuarioId, CancellationToken.None);
        var deMas = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarPagoCuentaAsync(venta.Id_Ventas, "Efectivo", venta.Total - 4999m, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("saldo", deMas.Message);

        var movimientos = await ambito.Db.CajasMovimientos.OrderBy(x => x.Id_Cajas_Movimientos).ToListAsync();
        Assert.Equal(2, movimientos.Count);
        Assert.All(movimientos, m => Assert.Equal("Ingreso", m.Tipo));
        Assert.Equal(5000m, movimientos.Sum(m => m.Importe));
        var estado = await ambito.Sprint.ObtenerEstadoCajaAsync(CancellationToken.None);
        Assert.Equal(15000m, estado.Saldo);
        Assert.Equal(3000m, estado.SaldosPorMedio.Single(x => x.Medio == "Débito").Saldo);
        Assert.Equal(2000m, estado.SaldosPorMedio.Single(x => x.Medio == "Crédito").Saldo);

        var ventaContado = await ambito.Sprint.RegistrarVentaAsync(ambito.VentaProducto("Contado"), ambito.UsuarioId, CancellationToken.None);
        var contado = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarPagoCuentaAsync(ventaContado.Id_Ventas, "Efectivo", 1m, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("no es a crédito", contado.Message);
    }

    [Fact]
    public void Los_permisos_de_credito_dejan_afuera_a_funcionario_y_stock()
    {
        var consulta = typeof(CuentasPorCobrarController).GetCustomAttribute<AuthorizeAttribute>()!.Roles!;
        Assert.Equal(RolesAutoBrillo.CuentasPorCobrar, consulta);
        Assert.Contains("Supervisor", consulta);
        Assert.DoesNotContain("Stock", consulta.Split(','));
        Assert.DoesNotContain("Funcionario", consulta.Split(','));
        var pago = typeof(CuentasPorCobrarController).GetMethod(nameof(CuentasPorCobrarController.Pagar))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles;
        Assert.Equal(RolesAutoBrillo.AdministracionCaja, pago);
        Assert.Equal(RolesAutoBrillo.AdministracionCaja, typeof(OperacionesController).GetMethod(nameof(OperacionesController.Cobrar))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Administrador", typeof(PersonasController).GetMethod("Editar")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Administrador", typeof(PersonasController).GetMethod("Crear")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);

        var raiz = Raiz();
        var sql = File.ReadAllText(Path.Combine(raiz, "supabase", "migrations", "20261210180000_limite_credito_y_cliente_en_venta.sql"));
        Assert.Contains("LimiteCredito", sql);
        Assert.Contains("Id_Personas", sql);
        var personas = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Personas.razor"));
        var ventas = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Ventas.razor"));
        var cuentas = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "CuentasPorCobrar.razor"));
        var menu = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor"));
        Assert.Contains("Límite de crédito", personas);
        Assert.Contains("persona-limite", personas);
        Assert.Contains("venta-cliente", ventas);
        Assert.Contains("venta-credito-disponible", ventas);
        Assert.Contains("Crédito disponible", cuentas);
        Assert.Contains("Solo ventas con saldo", cuentas);
        Assert.Contains("btn btn-primary", cuentas);
        Assert.Contains("href=\"cuentas-por-cobrar\"", menu);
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
        public int ShampooId { get; private set; }
        public Persona Cliente { get; private set; } = null!;
        private int VehiculoId { get; set; }
        private int ServicioId { get; set; }
        private int AdicionalId { get; set; }
        private int FuncionarioId { get; set; }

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

        public Venta VentaProducto(string condicion) => new()
        {
            Condicion = condicion,
            Id_Personas = condicion == "Crédito" ? Cliente.Id_Personas : null,
            Detalles = [new VentaDetalle { Id_Productos = ShampooId, Cantidad = 1 }]
        };

        public Venta VentaLavado(int idLavado, string condicion) => new()
        {
            Id_Lavados = idLavado,
            Condicion = condicion,
            Id_Personas = Cliente.Id_Personas,
            Detalles =
            [
                new VentaDetalle { Id_Productos = ServicioId, Cantidad = 1 },
                new VentaDetalle { Id_Productos = AdicionalId, Cantidad = 1 },
                new VentaDetalle { Id_Productos = ShampooId, Cantidad = 1 }
            ]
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
            Cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, LimiteCredito = 500000m, Tipos = [new TipoPersona { Descripcion = "Cliente" }] };
            var funcionario = new Persona { Nombre = "Luis", Documento = "2", Activo = true, Tipos = [new TipoPersona { Descripcion = "Funcionario" }] };
            var servicio = new Producto { Descripcion = "Lavado completo", PrecioDeVenta = 40000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Servicio" }] };
            var adicional = new Producto { Descripcion = "Cera", PrecioDeVenta = 10000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Adicional" }] };
            var shampoo = new Producto { Descripcion = "Shampoo", PrecioDeVenta = 8000, PrecioDeCosto = 3000, StockActual = 20, Activo = true, Tipos = [new TipoProducto { Descripcion = "Producto" }] };
            var tipoAuto = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, Cliente, funcionario, servicio, adicional, shampoo, tipoAuto);
            await Db.SaveChangesAsync();
            var vehiculo = new Vehiculo { Patente = "ABC123", Id_Personas = Cliente.Id_Personas, Id_Tipos_Vehiculos = tipoAuto.Id_Tipos_Vehiculos, Activo = true };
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
