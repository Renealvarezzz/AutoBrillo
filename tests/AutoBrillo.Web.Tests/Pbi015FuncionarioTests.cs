using System.Security.Claims;
using AutoBrillo.Api.Contratos;
using AutoBrillo.Api.Controllers;
using AutoBrillo.Api.Seguridad;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Repository.Datos;
using AutoBrillo.Web.Servicios;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoBrillo.Web.Tests;

public class Pbi015FuncionarioTests
{
    [Fact]
    public void El_rol_de_acceso_es_Funcionario_en_singular()
    {
        Assert.Equal("Funcionario", RolesAutoBrillo.Funcionario);
        Assert.Equal("Funcionario", RolesPantalla.Funcionario);
        var migracion = File.ReadAllText(Path.Combine(Raiz(), "supabase", "migrations", "20261202090000_renombrar_rol_funcionario.sql"));
        Assert.Contains("set \"Descripcion\" = 'Funcionario'", migracion);
        Assert.Contains("where \"Descripcion\" = 'Funcionarios'", migracion);
    }

    [Fact]
    public void La_consulta_propia_no_acepta_el_id_de_persona_del_cliente()
    {
        var metodo = typeof(MiActividadController).GetMethod(nameof(MiActividadController.Obtener));
        Assert.NotNull(metodo);
        Assert.DoesNotContain(metodo!.GetParameters(), p => p.Name!.Contains("persona", StringComparison.OrdinalIgnoreCase));
        var propio = typeof(MiActividadController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single();
        Assert.Equal(RolesAutoBrillo.Funcionario, propio.Roles);
        var operacion = typeof(OperacionesController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single();
        Assert.DoesNotContain(RolesAutoBrillo.Funcionario, operacion.Roles!.Split(','));
        var programa = File.ReadAllText(Path.Combine(Raiz(), "src", "AutoBrillo.Api", "Program.cs"));
        Assert.Contains("ExtensionesUsuario.ClaimPersona", programa);
        Assert.Contains("usuario.Id_Personas", programa);
    }

    [Fact]
    public async Task Sin_persona_vinculada_responde_el_mensaje_y_no_consulta_datos()
    {
        var repo = new RepositorioEspia();
        var controller = Controlador(repo);
        var resultado = await controller.Obtener(null, null, CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(resultado);
        var cuerpo = Assert.IsType<MiActividadResponse>(ok.Value);

        Assert.False(cuerpo.Vinculado);
        Assert.Equal(MiActividadController.MensajeSinPersona, cuerpo.Mensaje);
        Assert.Empty(cuerpo.Lavados);
        Assert.Empty(cuerpo.Comisiones);
        Assert.Equal(0m, cuerpo.Total);
        Assert.Equal(0, repo.Llamados);
    }

    [Fact]
    public async Task La_persona_sale_del_claim_del_usuario_autenticado()
    {
        var repo = new RepositorioEspia();
        var controller = Controlador(repo, idPersona: 8);
        await controller.Obtener(new DateTime(2026, 3, 1), new DateTime(2026, 3, 31), CancellationToken.None);

        Assert.Equal(1, repo.Llamados);
        Assert.Equal(8, repo.IdPersona);
        Assert.Equal(new DateTime(2026, 3, 1), repo.Desde);
        Assert.Equal(new DateTime(2026, 3, 31), repo.Hasta);
    }

    [Fact]
    public async Task El_funcionario_ve_solo_sus_lavados_y_el_total_excluye_anuladas()
    {
        await using var ambito = await Ambito.CrearAsync();
        var propio = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 3, 2, 9, 0, 0), 1, ambito.FuncionarioId), ambito.UsuarioId, CancellationToken.None);
        var ajeno = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 3, 2, 11, 0, 0), 2, ambito.OtroFuncionarioId), ambito.UsuarioId, CancellationToken.None);
        var ventaPropia = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(propio.Id_Lavados), ambito.UsuarioId, CancellationToken.None);
        var ventaAjena = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(ajeno.Id_Lavados), ambito.UsuarioId, CancellationToken.None);
        var segunda = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 4, 2, 9, 0, 0), 3, ambito.FuncionarioId), ambito.UsuarioId, CancellationToken.None);
        var ventaAbril = await ambito.Sprint.RegistrarVentaAsync(ambito.NuevaVenta(segunda.Id_Lavados), ambito.UsuarioId, CancellationToken.None);

        var ventas = await ambito.Db.Ventas.OrderBy(x => x.Id_Ventas).ToListAsync();
        ventas.Single(x => x.Id_Ventas == ventaPropia.Id_Ventas).Fecha = new DateTime(2026, 3, 2, 10, 0, 0);
        ventas.Single(x => x.Id_Ventas == ventaAjena.Id_Ventas).Fecha = new DateTime(2026, 3, 2, 12, 0, 0);
        ventas.Single(x => x.Id_Ventas == ventaAbril.Id_Ventas).Fecha = new DateTime(2026, 4, 2, 10, 0, 0);
        (await ambito.Db.Comisiones.SingleAsync(x => x.Id_Ventas == ventaAbril.Id_Ventas)).Anulada = true;
        await ambito.Db.SaveChangesAsync();

        var todo = await ambito.Sprint.ConsultarActividadPropiaAsync(ambito.FuncionarioId, null, null, CancellationToken.None);
        Assert.Equal(2, todo.Lavados.Count);
        Assert.DoesNotContain(todo.Lavados, x => x.Id_Lavados == ajeno.Id_Lavados);
        Assert.Equal(2, todo.Comisiones.Count);
        Assert.DoesNotContain(todo.Comisiones, x => x.Id_Ventas == ventaAjena.Id_Ventas);
        Assert.Equal(todo.Comisiones.Where(x => !x.Anulada).Sum(x => x.Importe), todo.TotalNoAnuladas);

        var marzo = await ambito.Sprint.ConsultarActividadPropiaAsync(ambito.FuncionarioId, new DateTime(2026, 3, 1), new DateTime(2026, 3, 31), CancellationToken.None);
        var comisionMarzo = Assert.Single(marzo.Comisiones);
        Assert.Equal(ventaPropia.Id_Ventas, comisionMarzo.Id_Ventas);
        Assert.False(comisionMarzo.Anulada);
        Assert.Equal(comisionMarzo.Importe, marzo.TotalNoAnuladas);
        Assert.Equal(2, marzo.Lavados.Count);

        var abril = await ambito.Sprint.ConsultarActividadPropiaAsync(ambito.FuncionarioId, new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), CancellationToken.None);
        Assert.True(Assert.Single(abril.Comisiones).Anulada);
        Assert.Equal(0m, abril.TotalNoAnuladas);

        var ajenoConsulta = await ambito.Sprint.ConsultarActividadPropiaAsync(ambito.OtroFuncionarioId, null, null, CancellationToken.None);
        Assert.Equal(ajeno.Id_Lavados, Assert.Single(ajenoConsulta.Lavados).Id_Lavados);
        Assert.Equal(ventaAjena.Id_Ventas, Assert.Single(ajenoConsulta.Comisiones).Id_Ventas);
    }

    [Fact]
    public void La_pantalla_muestra_sus_columnas_y_no_permite_operar_lavados_ni_ventas()
    {
        var raiz = Raiz();
        var pagina = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "MiActividad.razor"));
        var codigo = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "MiActividad.razor.cs"));
        var menu = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor"));

        Assert.Contains("Fecha", pagina);
        Assert.Contains("Vehículo", pagina);
        Assert.Contains("Servicios", pagina);
        Assert.Contains("Estado", pagina);
        Assert.Contains("Venta", pagina);
        Assert.Contains("Porcentaje", pagina);
        Assert.Contains("Importe", pagina);
        Assert.Contains("Anulada", pagina);
        Assert.Contains("no anuladas", pagina);
        Assert.Contains("api/mi-actividad", codigo);
        Assert.DoesNotContain("Id_Personas", codigo);
        Assert.DoesNotContain("finalizar", pagina);
        Assert.DoesNotContain("api/ventas", codigo);
        Assert.DoesNotContain(">Editar</button>", pagina);
        Assert.Contains("mi-actividad", menu);
        Assert.Contains("Mis lavados", menu);
    }

    private static MiActividadController Controlador(RepositorioEspia repo, int? idPersona = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, RolesAutoBrillo.Funcionario) };
        if (idPersona is int id) claims.Add(new Claim(ExtensionesUsuario.ClaimPersona, id.ToString()));
        var controller = new MiActividadController(repo);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
        };
        return controller;
    }

    private static string Raiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "AutoBrillo.slnx"))) carpeta = carpeta.Parent;
        return carpeta!.FullName;
    }

    private sealed class RepositorioEspia : IRepositorioSprintTres
    {
        public int Llamados { get; private set; }
        public int IdPersona { get; private set; }
        public DateTime? Desde { get; private set; }
        public DateTime? Hasta { get; private set; }

        public Task<ActividadPropia> ConsultarActividadPropiaAsync(int idPersona, DateTime? desde, DateTime? hasta, CancellationToken ct)
        {
            Llamados++;
            IdPersona = idPersona;
            Desde = desde;
            Hasta = hasta;
            return Task.FromResult(new ActividadPropia([], [], 0));
        }

        public Task<List<Lavado>> ObtenerLavadosAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<Lavado> RegistrarLavadoAsync(Lavado lavado, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<Lavado> ActualizarLavadoAsync(int id, Lavado entrada, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> FinalizarLavadoAsync(int id, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task AnularLavadoAsync(int id, string motivo, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<List<Venta>> ObtenerVentasAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<Venta> RegistrarVentaAsync(Venta venta, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task RegistrarCobroAsync(int id, string medio, decimal importe, int usuario, bool operaCaja, CancellationToken ct) => throw new NotSupportedException();
        public Task AnularVentaAsync(int id, string motivo, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<EstadoCaja> ObtenerEstadoCajaAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<Caja> AbrirCajaAsync(decimal montoInicial, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task RegistrarMovimientoCajaAsync(string tipo, string concepto, decimal importe, string medio, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<Caja> CerrarCajaAsync(int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<AgendaReservas> ObtenerReservasAsync(DateTime? fecha, string? estado, CancellationToken ct) => throw new NotSupportedException();
        public Task<Reserva> RegistrarReservaAsync(Reserva reserva, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<Reserva> ActualizarReservaAsync(int id, Reserva entrada, CancellationToken ct) => throw new NotSupportedException();
        public Task<Reserva> MarcarReservaAtendidaAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task<EstadoCredito> ObtenerCuentasPorCobrarAsync(int? idPersona, bool soloConSaldo, CancellationToken ct) => throw new NotSupportedException();
        public Task RegistrarPagoCuentaAsync(int id, string medio, decimal importe, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task AnularMovimientoCajaAsync(int id, string motivo, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<List<AnulacionListada>> ObtenerAnulacionesAsync(DateTime? desde, DateTime? hasta, string? tipo, CancellationToken ct) => throw new NotSupportedException();
        public Task<ReporteStock> ObtenerReporteStockAsync(DateTime? desde, DateTime? hasta, int? idProducto, CancellationToken ct) => throw new NotSupportedException();
        public Task<ReporteCaja> ObtenerReporteCajaAsync(DateTime? desde, DateTime? hasta, CancellationToken ct) => throw new NotSupportedException();
        public Task<decimal> ObtenerPorcentajeAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task GuardarPorcentajeAsync(decimal porcentaje, int usuario, CancellationToken ct) => throw new NotSupportedException();
        public Task<List<Comision>> ObtenerComisionesAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Ambito : IAsyncDisposable
    {
        private readonly SqliteConnection conexion;
        public AutoBrilloDbContext Db { get; }
        public RepositorioSprintTres Sprint { get; }
        public int UsuarioId { get; private set; }
        public int FuncionarioId { get; private set; }
        public int OtroFuncionarioId { get; private set; }
        public int VehiculoId { get; private set; }
        public int ServicioId { get; private set; }
        public int AdicionalId { get; private set; }
        public int ShampooId { get; private set; }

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

        public Lavado NuevoLavado(DateTime fecha, int sector, int funcionario) => new()
        {
            Id_Vehiculos = VehiculoId,
            Sector = sector,
            Fecha = fecha,
            Servicios =
            [
                new LavadoServicio { Id_Productos = ServicioId },
                new LavadoServicio { Id_Productos = AdicionalId, EsAdicional = true }
            ],
            Participantes = [new LavadoParticipante { Id_Personas = funcionario }]
        };

        public Venta NuevaVenta(int idLavado) => new()
        {
            Id_Lavados = idLavado,
            Condicion = "Contado",
            Detalles =
            [
                new VentaDetalle { Id_Productos = ServicioId, Cantidad = 1 },
                new VentaDetalle { Id_Productos = AdicionalId, Cantidad = 1 },
                new VentaDetalle { Id_Productos = ShampooId, Cantidad = 1 }
            ]
        };

        private async Task SembrarAsync()
        {
            var usuario = new Usuario { Nombre = "admin", Password = "x", Activo = true };
            var clienteTipo = new TipoPersona { Descripcion = "Cliente" };
            var funcionarioTipo = new TipoPersona { Descripcion = "Funcionario" };
            var cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, Tipos = [clienteTipo] };
            var funcionario = new Persona { Nombre = "Luis", Documento = "2", Activo = true, Tipos = [funcionarioTipo] };
            var otro = new Persona { Nombre = "Marta", Documento = "3", Activo = true, Tipos = [funcionarioTipo] };
            var tipoServicio = new TipoProducto { Descripcion = "Servicio" };
            var tipoAdicional = new TipoProducto { Descripcion = "Adicional" };
            var tipoProducto = new TipoProducto { Descripcion = "Producto" };
            var servicio = new Producto { Descripcion = "Lavado completo", PrecioDeVenta = 40000, Activo = true, Tipos = [tipoServicio] };
            var adicional = new Producto { Descripcion = "Cera", PrecioDeVenta = 10000, Activo = true, Tipos = [tipoAdicional] };
            var shampoo = new Producto { Descripcion = "Shampoo", PrecioDeVenta = 8000, PrecioDeCosto = 3000, StockActual = 20, Activo = true, Tipos = [tipoProducto] };
            var tipoAuto = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, cliente, funcionario, otro, servicio, adicional, shampoo, tipoAuto);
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
            FuncionarioId = funcionario.Id_Personas;
            OtroFuncionarioId = otro.Id_Personas;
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
