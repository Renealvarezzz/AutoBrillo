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

public class Pbi011ReservasTests
{
    [Fact]
    public void Dos_turnos_de_una_hora_se_pisan_hasta_el_minuto_anterior()
    {
        var inicio = new DateTime(2026, 8, 1, 10, 0, 0);
        Assert.True(ReglasReservas.SeSolapan(inicio, inicio.AddMinutes(59)));
        Assert.False(ReglasReservas.SeSolapan(inicio, inicio.AddHours(1)));
        Assert.Throws<ReglaNegocioException>(() => ReglasReservas.ValidarMarcaAtendida("Pendiente", inicio, inicio.AddMinutes(31)));
        ReglasReservas.ValidarMarcaAtendida("Pendiente", inicio, inicio.AddMinutes(30));
    }

    [Fact]
    public async Task Un_lavado_registrado_ocupa_el_sector_durante_una_hora()
    {
        await using var ambito = await Ambito.CrearAsync();
        await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 7, 1, 10, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        var pisado = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 7, 1, 10, 30, 0), 1), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("ocupado", pisado.Message);
        var siguiente = await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(new DateTime(2026, 7, 1, 11, 0, 0), 1), ambito.UsuarioId, CancellationToken.None);
        Assert.True(siguiente.Id_Lavados > 0);
    }

    [Fact]
    public async Task La_reserva_no_pisa_otra_ni_un_lavado_y_libera_el_sector_si_no_se_presenta()
    {
        await using var ambito = await Ambito.CrearAsync();
        var baseHora = ServicioOperativo.Ahora().AddHours(5);
        var inicio = new DateTime(baseHora.Year, baseHora.Month, baseHora.Day, baseHora.Hour, 0, 0);
        await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(inicio, 1), ambito.UsuarioId, CancellationToken.None);
        var solape = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(inicio.AddMinutes(20), 1), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("reservado", solape.Message);
        Assert.True((await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(inicio.AddHours(1), 1), ambito.UsuarioId, CancellationToken.None)).Id_Reservas > 0);
        Assert.True((await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(inicio, 2), ambito.UsuarioId, CancellationToken.None)).Id_Reservas > 0);

        var horaLavado = ServicioOperativo.Ahora().AddHours(8);
        await ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(horaLavado, 3), ambito.UsuarioId, CancellationToken.None);
        var bloqueada = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(horaLavado.AddMinutes(15), 3), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("lavado", bloqueada.Message);

        var ausente = ServicioOperativo.Ahora().AddMinutes(-45);
        var primera = await ambito.InsertarPendienteAsync(ausente, 4);
        var agenda = await ambito.Sprint.ObtenerReservasAsync(ausente.Date, null, CancellationToken.None);
        Assert.Equal(ReglasReservas.NoSePresento, agenda.Reservas.Single(x => x.Reserva.Id_Reservas == primera.Id_Reservas).Reserva.Estado);
        Assert.Equal(primera.Id_Reservas, (await ambito.Db.Reservas.AsNoTracking().SingleAsync(x => x.Id_Reservas == primera.Id_Reservas)).Id_Reservas);
        var libre = await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(inicio.AddHours(3), 4), ambito.UsuarioId, CancellationToken.None);
        Assert.True(libre.Id_Reservas > primera.Id_Reservas);
        var pasada = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(ausente, 5), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("ya pasó", pasada.Message);
    }

    [Fact]
    public async Task El_lavado_entra_en_un_sector_reservado_solo_si_la_reserva_esta_atendida()
    {
        await using var ambito = await Ambito.CrearAsync();
        var inicio = ServicioOperativo.Ahora().AddMinutes(-10);
        var reserva = await ambito.InsertarPendienteAsync(inicio, 6);
        var rechazado = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarLavadoAsync(ambito.NuevoLavado(inicio, 6), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("reservado", rechazado.Message);

        var atendida = await ambito.Sprint.MarcarReservaAtendidaAsync(reserva.Id_Reservas, CancellationToken.None);
        Assert.Equal(ReglasReservas.Atendida, atendida.Estado);
        Assert.NotNull(atendida.FechaAtencion);

        var lavado = ambito.NuevoLavado(inicio, 6);
        lavado.Id_Reservas = reserva.Id_Reservas;
        var creado = await ambito.Sprint.RegistrarLavadoAsync(lavado, ambito.UsuarioId, CancellationToken.None);
        Assert.Equal(reserva.Id_Reservas, creado.Id_Reservas);

        var temprano = await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(ServicioOperativo.Ahora().AddHours(3), 7), ambito.UsuarioId, CancellationToken.None);
        var antesDeHora = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.MarcarReservaAtendidaAsync(temprano.Id_Reservas, CancellationToken.None));
        Assert.Contains("horario", antesDeHora.Message);

        var tarde = await ambito.InsertarPendienteAsync(ServicioOperativo.Ahora().AddMinutes(-40), 8);
        var vencida = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.MarcarReservaAtendidaAsync(tarde.Id_Reservas, CancellationToken.None));
        Assert.Contains("30 minutos", vencida.Message);
        Assert.Equal(ReglasReservas.NoSePresento, (await ambito.Db.Reservas.AsNoTracking().SingleAsync(x => x.Id_Reservas == tarde.Id_Reservas)).Estado);
    }

    [Fact]
    public async Task La_agenda_filtra_por_fecha_y_solo_se_edita_una_pendiente_del_cliente()
    {
        await using var ambito = await Ambito.CrearAsync();
        var dia = ServicioOperativo.Ahora().Date.AddDays(2);
        var reserva = await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(dia.AddHours(9), 1), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(dia.AddDays(1).AddHours(9), 2), ambito.UsuarioId, CancellationToken.None);
        var agenda = await ambito.Sprint.ObtenerReservasAsync(dia, null, CancellationToken.None);
        var fila = Assert.Single(agenda.Reservas);
        Assert.Equal(1, fila.Reserva.Sector);
        Assert.Equal(ReglasReservas.Pendiente, fila.Reserva.Estado);
        Assert.Equal(DateTimeKind.Unspecified, agenda.Ahora.Kind);

        var editada = await ambito.Sprint.ActualizarReservaAsync(reserva.Id_Reservas, ambito.NuevaReserva(dia.AddHours(9), 3), CancellationToken.None);
        Assert.Equal(3, editada.Sector);
        var ajena = ambito.NuevaReserva(dia.AddHours(15), 4);
        ajena.Id_Vehiculos = ambito.OtroVehiculoId;
        var error = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarReservaAsync(ajena, ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("vehículo", error.Message);

        var enCurso = await ambito.InsertarPendienteAsync(ServicioOperativo.Ahora().AddMinutes(-5), 9);
        await ambito.Sprint.MarcarReservaAtendidaAsync(enCurso.Id_Reservas, CancellationToken.None);
        var bloqueo = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.ActualizarReservaAsync(enCurso.Id_Reservas, ambito.NuevaReserva(ServicioOperativo.Ahora().AddMinutes(-5), 5), CancellationToken.None));
        Assert.Contains("pendiente", bloqueo.Message);
    }

    [Fact]
    public async Task La_agenda_se_ordena_por_hora_y_no_acepta_una_reserva_pasada()
    {
        await using var ambito = await Ambito.CrearAsync();
        var dia = ServicioOperativo.Ahora().Date.AddDays(4);
        await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(dia.AddHours(11), 1), ambito.UsuarioId, CancellationToken.None);
        await ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(dia.AddHours(10), 3), ambito.UsuarioId, CancellationToken.None);
        var agenda = await ambito.Sprint.ObtenerReservasAsync(dia, null, CancellationToken.None);
        Assert.Equal(10, agenda.Reservas[0].Reserva.Fecha.Hour);
        Assert.Equal(11, agenda.Reservas[1].Reserva.Fecha.Hour);

        var pasada = await Assert.ThrowsAsync<ReglaNegocioException>(() => ambito.Sprint.RegistrarReservaAsync(ambito.NuevaReserva(ServicioOperativo.Ahora().AddHours(-2), 5), ambito.UsuarioId, CancellationToken.None));
        Assert.Contains("ya pasó", pasada.Message);
    }

    [Fact]
    public void Reservas_es_de_operacion_y_la_migracion_pide_btree_gist()
    {
        var roles = typeof(ReservasController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Roles!;
        Assert.Equal(RolesAutoBrillo.Reservas, roles);
        Assert.DoesNotContain("Funcionario", roles.Split(','));
        Assert.DoesNotContain("Stock", roles.Split(','));

        var sql = File.ReadAllText(Path.Combine(Raiz(), "supabase", "migrations", "20261202110000_crear_reservas.sql"));
        Assert.Contains("alter table public.reservas enable row level security;", sql);
        Assert.Contains("btree_gist", sql);
        Assert.Contains("reservas_sin_solape", sql);
        Assert.Contains("create extension if not exists btree_gist", sql);

        var raiz = Raiz();
        var pagina = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Reservas.razor"));
        var codigo = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Reservas.razor.cs"));
        Assert.Contains("Fosa", pagina);
        Assert.Contains("Estado", pagina);
        Assert.Contains("btn-group btn-group-sm", pagina);
        Assert.Contains("aria-label=\"Editar reserva\"", pagina);
        Assert.Contains("aria-label=\"Marcar reserva atendida\"", pagina);
        Assert.DoesNotContain("DateTime.Now", codigo);
        Assert.Contains("api/reservas", codigo);
        Assert.Contains("href=\"reservas\"", File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Shared", "MainLayout.razor")));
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
        public int OtroVehiculoId { get; private set; }
        private int VehiculoId { get; set; }
        private int ClienteId { get; set; }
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

        public Lavado NuevoLavado(DateTime fecha, int sector) => new()
        {
            Id_Vehiculos = VehiculoId,
            Sector = sector,
            Fecha = fecha,
            Servicios = [new LavadoServicio { Id_Productos = ServicioId }, new LavadoServicio { Id_Productos = AdicionalId, EsAdicional = true }],
            Participantes = [new LavadoParticipante { Id_Personas = FuncionarioId }]
        };

        public async Task<Reserva> InsertarPendienteAsync(DateTime fecha, int sector)
        {
            var reserva = NuevaReserva(fecha, sector);
            reserva.Estado = ReglasReservas.Pendiente;
            reserva.Id_Usuarios = UsuarioId;
            Db.Reservas.Add(reserva);
            await Db.SaveChangesAsync();
            return reserva;
        }

        public Reserva NuevaReserva(DateTime fecha, int sector) => new()
        {
            Id_Personas = ClienteId,
            Id_Vehiculos = VehiculoId,
            Sector = sector,
            Id_Fosas = sector,
            Fecha = fecha
        };

        private async Task SembrarAsync()
        {
            var usuario = new Usuario { Nombre = "supervisor", Password = "x", Activo = true };
            var tipoCliente = new TipoPersona { Descripcion = "Cliente" };
            var cliente = new Persona { Nombre = "Ana", Documento = "1", Activo = true, Tipos = [tipoCliente] };
            var otroCliente = new Persona { Nombre = "Eva", Documento = "9", Activo = true, Tipos = [tipoCliente] };
            var funcionario = new Persona { Nombre = "Luis", Documento = "2", Activo = true, Tipos = [new TipoPersona { Descripcion = "Funcionario" }] };
            var servicio = new Producto { Descripcion = "Lavado completo", PrecioDeVenta = 40000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Servicio" }] };
            var adicional = new Producto { Descripcion = "Cera", PrecioDeVenta = 10000, Activo = true, Tipos = [new TipoProducto { Descripcion = "Adicional" }] };
            var tipoAuto = new TipoVehiculo { Descripcion = "Auto", Activo = true };
            Db.AddRange(usuario, cliente, otroCliente, funcionario, servicio, adicional, tipoAuto);
            await Db.SaveChangesAsync();
            var vehiculo = new Vehiculo { Patente = "XYZ999", Id_Personas = cliente.Id_Personas, Id_Tipos_Vehiculos = tipoAuto.Id_Tipos_Vehiculos, Activo = true };
            var otro = new Vehiculo { Patente = "AAA111", Id_Personas = otroCliente.Id_Personas, Id_Tipos_Vehiculos = tipoAuto.Id_Tipos_Vehiculos, Activo = true };
            Db.Vehiculos.AddRange(vehiculo, otro);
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
            OtroVehiculoId = otro.Id_Vehiculos;
            ServicioId = servicio.Id_Productos;
            AdicionalId = adicional.Id_Productos;
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }
}
