using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using AutoBrillo.Api;
using AutoBrillo.Api.Controllers;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Repository.Repositorios;
using AutoBrillo.Web.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace AutoBrillo.Web.Tests;

public class Pbi017SeguridadTests : IClassFixture<FabricaApi>
{
    private const string Secreto = "clave-de-prueba-sprint-5-autobrillo-0123456789";
    private readonly FabricaApi fabrica;

    public Pbi017SeguridadTests(FabricaApi fabrica) => this.fabrica = fabrica;

    [Fact]
    public void Cada_accion_exige_autenticacion_o_declara_que_es_publica()
    {
        var acciones = typeof(AuthController).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Controller"))
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes().OfType<HttpMethodAttribute>().Any())
                .Select(m => (Controlador: t, Metodo: m)))
            .ToList();

        Assert.NotEmpty(acciones);
        foreach (var (controlador, metodo) in acciones)
        {
            var anonima = metodo.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                || controlador.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
            var protegida = metodo.GetCustomAttribute<AuthorizeAttribute>() is not null
                || controlador.GetCustomAttribute<AuthorizeAttribute>() is not null;
            Assert.True(anonima || protegida, $"{controlador.Name}.{metodo.Name} no declara autorización.");
        }

        var publicas = acciones.Where(a => a.Metodo.GetCustomAttribute<AllowAnonymousAttribute>() is not null).Select(a => a.Metodo.Name).ToList();
        Assert.Equal(["Login"], publicas);
    }

    [Theory]
    [InlineData("GET", "/api/ventas")]
    [InlineData("GET", "/api/lavados")]
    [InlineData("GET", "/api/caja")]
    [InlineData("GET", "/api/personas")]
    [InlineData("GET", "/api/cuentas-por-cobrar")]
    [InlineData("GET", "/api/cancelaciones")]
    [InlineData("GET", "/api/reportes/stock")]
    [InlineData("GET", "/api/reportes/caja")]
    [InlineData("GET", "/api/reservas")]
    [InlineData("GET", "/api/mi-actividad")]
    [InlineData("GET", "/api/compras")]
    [InlineData("GET", "/api/usuarios")]
    [InlineData("GET", "/api/auth/me")]
    public async Task Sin_token_la_ruta_responde_401(string metodo, string ruta)
    {
        using var cliente = fabrica.CreateClient();
        var respuesta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), ruta));
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task El_login_y_el_health_siguen_siendo_publicos()
    {
        using var cliente = fabrica.CreateClient();
        var health = await cliente.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new { });
        Assert.NotEqual(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Theory]
    [InlineData("Stock", "GET", "/api/ventas")]
    [InlineData("Stock", "GET", "/api/caja")]
    [InlineData("Stock", "GET", "/api/reportes/caja")]
    [InlineData("Stock", "GET", "/api/cancelaciones")]
    [InlineData("Funcionario", "GET", "/api/ventas")]
    [InlineData("Funcionario", "GET", "/api/reportes/stock")]
    [InlineData("Funcionario", "GET", "/api/cuentas-por-cobrar")]
    [InlineData("Supervisor", "GET", "/api/caja")]
    [InlineData("Supervisor", "POST", "/api/caja/abrir")]
    [InlineData("Supervisor", "POST", "/api/cuentas-por-cobrar/1/pagos")]
    [InlineData("Caja", "GET", "/api/reportes/stock")]
    [InlineData("Caja", "GET", "/api/cancelaciones")]
    [InlineData("Caja", "POST", "/api/ventas/1/anular")]
    public async Task Un_rol_sin_permiso_recibe_403(string rol, string metodo, string ruta)
    {
        using var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", Token(rol));
        var respuesta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), ruta));
        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public void La_matriz_y_la_estrategia_de_respaldo_estan_escritas()
    {
        var raiz = Raiz();
        var matriz = File.ReadAllText(Path.Combine(raiz, "docs", "matriz-permisos.md"));
        var respaldo = File.ReadAllText(Path.Combine(raiz, "docs", "estrategia-respaldo.md"));
        var interfaz = File.ReadAllText(Path.Combine(raiz, "docs", "revision-interfaz-sprint5.md"));
        Assert.Contains("Cuentas por cobrar", matriz);
        Assert.Contains("401", matriz);
        Assert.Contains("403", matriz);
        Assert.Contains("Frecuencia", respaldo);
        Assert.Contains("Retención", respaldo);
        Assert.Contains("pg_restore", respaldo);
        Assert.Contains("guia-interfaz.md", interfaz);
    }

    private static string Raiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "AutoBrillo.slnx"))) carpeta = carpeta.Parent;
        return carpeta!.FullName;
    }

    [Fact]
    public async Task Sin_conexion_la_web_avisa_y_no_descarta_el_formulario()
    {
        var http = new HttpClient(new RedCaida()) { BaseAddress = new Uri("http://localhost/") };
        var operaciones = new ServicioOperaciones(http);
        var gestion = new ServicioGestion(http);
        var error = await Assert.ThrowsAsync<SinConexionException>(() => operaciones.ObtenerAsync<List<string>>("api/ventas"));
        Assert.Equal(MensajesConexion.Texto, error.Message);
        Assert.Contains("datos ya guardados", error.Message);
        Assert.Equal(MensajesConexion.Texto, await operaciones.PostAsync("api/ventas", new { condicion = "Contado" }));
        await Assert.ThrowsAsync<SinConexionException>(() => gestion.ObtenerPersonasAsync());
        Assert.Equal(MensajesConexion.Texto, await gestion.GuardarPersonaAsync(new PersonaEdicionDto { Nombre = "Ana", Documento = "1" }));
    }

    private static string Token(string rol)
    {
        var credenciales = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secreto)), SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Name, "prueba"),
            new Claim(ClaimTypes.Role, rol)
        };
        var token = new JwtSecurityToken("AutoBrillo.Api", "AutoBrillo.Web", claims, expires: DateTime.UtcNow.AddHours(1), signingCredentials: credenciales);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class RedCaida : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("No hay red.");
    }
}

public sealed class FabricaApi : WebApplicationFactory<MarcadorEnsamblado>
{
    static FabricaApi()
    {
        Environment.SetEnvironmentVariable("CONNECTION_STRING", "Host=127.0.0.1;Port=1;Database=autobrillo;Username=test;Password=test");
        Environment.SetEnvironmentVariable("JWT_SECRET", "clave-de-prueba-sprint-5-autobrillo-0123456789");
        Environment.SetEnvironmentVariable("JWT_ISSUER", "AutoBrillo.Api");
        Environment.SetEnvironmentVariable("JWT_AUDIENCE", "AutoBrillo.Web");
    }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(IUserRepository));
            if (descriptor is not null) services.Remove(descriptor);
            services.AddScoped<IUserRepository, UsuariosDePrueba>();
        });
    }

    private sealed class UsuariosDePrueba : IUserRepository
    {
        public Task<Usuario?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Usuario?>(new Usuario { Id_Usuarios = id, Nombre = "prueba", Activo = true });

        public Task<List<Usuario>> ObtenerTodosAsync(CancellationToken cancellationToken = default) => Task.FromResult(new List<Usuario>());
        public Task<Usuario?> ObtenerPorNombreAsync(string nombre, CancellationToken cancellationToken = default) => Task.FromResult<Usuario?>(null);
        public Task<bool> ExisteNombreAsync(string nombre, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> PersonaYaVinculadaAsync(int idPersona, int? excluirUsuarioId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AgregarAsync(Usuario usuario, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Eliminar(Usuario usuario) { }
        public Task GuardarCambiosAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
