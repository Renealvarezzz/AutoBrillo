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

public class Pbi011FosasTests
{
    [Fact]
    public async Task Hay_diez_fosas_sin_numeros_repetidos_y_el_administrador_las_administra()
    {
        await using var ambito = await Ambito.CrearAsync();
        var fosas = await ambito.Fosas.ObtenerAsync(CancellationToken.None);
        Assert.Equal(10, fosas.Count);
        Assert.Equal(Enumerable.Range(1, 10), fosas.Select(f => f.Numero));
        Assert.All(fosas, f => Assert.Equal($"Fosa {f.Numero}", f.Nombre));
        Assert.Equal(10, fosas.Select(f => f.Numero).Distinct().Count());

        var nueva = await ambito.Fosas.AgregarAsync(11, "Fosa exterior", CancellationToken.None);
        Assert.Equal(11, nueva.Numero);
        Assert.True(nueva.Activa);
        var renombrada = await ambito.Fosas.ActualizarAsync(nueva.Id_Fosas, "Box exterior", true, CancellationToken.None);
        Assert.Equal("Box exterior", renombrada.Nombre);
        var apagada = await ambito.Fosas.ActualizarAsync(nueva.Id_Fosas, "Box exterior", false, CancellationToken.None);
        Assert.False(apagada.Activa);
        var prendida = await ambito.Fosas.ActualizarAsync(nueva.Id_Fosas, "Box exterior", true, CancellationToken.None);
        Assert.True(prendida.Activa);
        Assert.Equal(11, await ambito.Db.Fosas.CountAsync());
    }

    [Fact]
    public async Task Una_fosa_inactiva_no_entra_en_un_lavado_ni_en_una_reserva_y_no_se_apaga_con_trabajo()
    {
        await using var ambito = await Ambito.CrearAsync();
        var lavado = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 8, 10, 9, 0, 0), 4), ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(4, lavado.Sector);
        Assert.Equal(4, lavado.Id_Fosas);
        var guardado = await ambito.Db.Lavados.Include(l => l.Fosa).SingleAsync();
        Assert.Equal("Fosa 4", guardado.Fosa!.Nombre);

        var ocupada = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Fosas.ActualizarAsync(4, "Fosa 4", false, CancellationToken.None));
        Assert.Contains("lavado registrado", ocupada.Message);
        await ambito.Sprint.AnularLavadoAsync(lavado.Id_Lavados, "se canceló el turno", ambito.UsuarioId, CancellationToken.None);

        var reserva = await ambito.Sprint.RegistrarReservaAsync(new Reserva
        {
            Id_Personas = ambito.ClienteId,
            Id_Vehiculos = ambito.VehiculoId,
            Sector = 4,
            Fecha = ServicioOperativo.Ahora().AddHours(3)
        }, ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(4, reserva.Id_Fosas);
        var conReserva = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Fosas.ActualizarAsync(4, "Fosa 4", false, CancellationToken.None));
        Assert.Contains("reserva futura", conReserva.Message);

        var libre = await ambito.Db.Fosas.SingleAsync(f => f.Numero == 7);
        libre.Activa = false;
        await ambito.Db.SaveChangesAsync();
        var lavadoRechazado = ambito.NuevoLavado(new DateTime(2026, 8, 10, 15, 0, 0), 7);
        var rechazo = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarLavadoAsync(lavadoRechazado, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("desactivada", rechazo.Message);
        var reservaRechazada = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarReservaAsync(new Reserva
        {
            Id_Personas = ambito.ClienteId,
            Id_Vehiculos = ambito.VehiculoId,
            Id_Fosas = libre.Id_Fosas,
            Fecha = ServicioOperativo.Ahora().AddHours(5)
        }, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("desactivada", reservaRechazada.Message);
        Assert.Equal("Fosa 7", (await ambito.Db.Fosas.SingleAsync(f => f.Numero == 7)).Nombre);
    }

    [Fact]
    public void La_pantalla_y_la_migracion_dejan_las_fosas_a_cargo_del_administrador()
    {
        Assert.Equal(RolesAutoBrillo.Administrador, typeof(FosasController).GetMethod(nameof(FosasController.Agregar))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal(RolesAutoBrillo.Administrador, typeof(FosasController).GetMethod(nameof(FosasController.Actualizar))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal(RolesAutoBrillo.Operacion, typeof(FosasController).GetMethod(nameof(FosasController.Obtener))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        var raiz = Raiz();
        var sql = File.ReadAllText(Path.Combine(raiz, "supabase", "migrations", "20261210180200_crear_fosas.sql"));
        Assert.Contains("alter table public.fosas enable row level security;", sql);
        Assert.Contains("Fosa ", sql);
        Assert.Contains("Id_Fosas", sql);
        var pagina = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Fosas.razor"));
        var lavados = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Lavados.razor"));
        var reservas = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Reservas.razor"));
        var ventas = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Ventas.razor"));
        Assert.Contains("aria-label=\"Editar fosa\"", pagina);
        Assert.Contains("btn btn-primary", pagina);
        Assert.Contains("lavado-fosa", lavados);
        Assert.Contains("reserva-sector", reservas);
        Assert.Contains("l.Fosa", ventas);
        Assert.Contains("href=\"fosas\"", File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor")));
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
        public RepositorioFosas Fosas { get; }
        public int UsuarioId { get; private set; }
        public int ClienteId { get; private set; }
        public int VehiculoId { get; private set; }
        private int ServicioId { get; set; }
        private int AdicionalId { get; set; }
        private int FuncionarioId { get; set; }

        private Ambito(SqliteConnection conexion, AutoBrilloDbContext db)
        {
            this.conexion = conexion;
            Db = db;
            Sprint = new RepositorioSprintTres(db, new ServicioOperativo(db));
            Fosas = new RepositorioFosas(db);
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

        private async Task SembrarAsync()
        {
            var usuario = new Usuario { Nombre = "ana", Password = "x", Activo = true };
            var cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, Tipos = [new TipoPersona { Descripcion = "Cliente" }] };
            var funcionario = new Persona { Nombre = "Luis", Documento = "2", Activo = true, Tipos = [new TipoPersona { Descripcion = "Funcionario" }] };
            var servicio = new Producto { Descripcion = "Lavado completo", PrecioDeVenta = 40000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Servicio" }] };
            var adicional = new Producto { Descripcion = "Cera", PrecioDeVenta = 10000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Adicional" }] };
            var tipo = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, cliente, funcionario, servicio, adicional, tipo);
            await Db.SaveChangesAsync();
            var vehiculo = new Vehiculo { Patente = "AAA111", Id_Personas = cliente.Id_Personas, Id_Tipos_Vehiculos = tipo.Id_Tipos_Vehiculos, Activo = true };
            Db.Vehiculos.Add(vehiculo);
            Db.PreciosServicios.Add(new PrecioServicio
            {
                Id_Productos = servicio.Id_Productos,
                Id_Tipos_Vehiculos = tipo.Id_Tipos_Vehiculos,
                Precio = 45000,
                Vigente = true,
                FechaActualizacion = ServicioOperativo.Ahora(),
                Id_Usuarios = usuario.Id_Usuarios
            });
            await Db.SaveChangesAsync();
            UsuarioId = usuario.Id_Usuarios;
            ClienteId = cliente.Id_Personas;
            VehiculoId = vehiculo.Id_Vehiculos;
            ServicioId = servicio.Id_Productos;
            AdicionalId = adicional.Id_Productos;
            FuncionarioId = funcionario.Id_Personas;
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }
}
