using AutoBrillo.Api.Contratos;
using AutoBrillo.Api.Controllers;
using AutoBrillo.Model.Entidades;
using AutoBrillo.Model.Reglas;
using AutoBrillo.Repository.Repositorios;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace AutoBrillo.Web.Tests;

public class InformeQaTests
{
    [Fact]
    public async Task Un_nombre_de_persona_demasiado_largo_responde_400()
    {
        var controller = new PersonasController(new PersonasQueNoGuardan(), new TiposQueNoExisten());
        var resultado = await controller.Crear(new PersonaRequest(new string('a', 300), "123456", new string('9', 40), [1]), CancellationToken.None);

        var error = Assert.IsType<BadRequestObjectResult>(resultado);
        var mensaje = error.Value!.GetType().GetProperty("mensaje")!.GetValue(error.Value)!.ToString();
        Assert.Contains("150", mensaje);
    }

    [Fact]
    public void El_mensaje_de_stock_nombra_el_producto()
    {
        var error = Assert.Throws<ReglaNegocioException>(() => ReglasNegocio.AplicarMovimiento(5, ReglasNegocio.Salida, 999, "Balde plegable"));
        Assert.Contains("Balde plegable", error.Message);
        Assert.Contains("hay 5", error.Message);
        Assert.Contains("999", error.Message);
    }

    [Fact]
    public void Las_migraciones_del_informe_son_idempotentes_y_dejan_rls()
    {
        var carpeta = Path.Combine(Raiz(), "supabase", "migrations");
        var faltantes = File.ReadAllText(Directory.GetFiles(carpeta, "*crear_faltantes_stock.sql").Single());
        var comisiones = File.ReadAllText(Directory.GetFiles(carpeta, "*redondear_comisiones_guaranies.sql").Single());
        Assert.Contains("create table if not exists public.faltantes_stock", faltantes);
        Assert.Contains("alter table public.faltantes_stock enable row level security;", faltantes);
        Assert.Contains("round(sum(\"Importe\"), 0)", comisiones);
        Assert.DoesNotContain("btree_gist", faltantes);
        Assert.DoesNotContain("btree_gist", comisiones);
    }

    [Fact]
    public void La_web_muestra_guaranies_con_punto_porcentaje_unico_y_textos_en_espanol()
    {
        var raiz = Raiz();
        var formato = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Servicios", "FormatoGuaranies.cs"));
        var comisiones = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Comisiones.razor"));
        var actividad = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "MiActividad.razor"));
        var index = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "wwwroot", "index.html"));
        var css = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "wwwroot", "css", "adminlte-autobrillo.css"));
        var caja = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Caja.razor"));
        var servicios = File.ReadAllText(Path.Combine(raiz, "src", "AutoBrillo.Web", "Pages", "Servicios.razor"));
        Assert.Contains("NumberGroupSeparator = \".\"", formato);
        Assert.Contains("Pct(", comisiones);
        Assert.Contains("Pct(", actividad);
        Assert.Contains("Saltar al contenido principal", index);
        Assert.Contains(">Saltar al contenido principal</a>", index);
        Assert.Contains("min-height: 30px", css);
        Assert.Contains("margin-inline-end: 0.85rem", css);
        Assert.Contains("Ver movimientos", caja);
        Assert.Contains("Historial de precios", servicios);
    }

    private static string Raiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "AutoBrillo.slnx"))) carpeta = carpeta.Parent;
        return carpeta!.FullName;
    }

    private sealed class PersonasQueNoGuardan : IPersonaRepository
    {
        public Task<List<Persona>> ObtenerTodosAsync(CancellationToken cancellationToken = default) => Task.FromResult(new List<Persona>());
        public Task<Persona?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult<Persona?>(null);
        public Task<bool> ExisteDocumentoAsync(string documento, int? excluirId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AgregarAsync(Persona persona, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No debía guardar.");
        public void Eliminar(Persona persona) { }
        public Task GuardarCambiosAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class TiposQueNoExisten : ITipoPersonaRepository
    {
        public Task<List<TipoPersona>> ObtenerTodosAsync(CancellationToken cancellationToken = default) => Task.FromResult(new List<TipoPersona>());
        public Task<TipoPersona?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult<TipoPersona?>(null);
        public Task<bool> ExisteDescripcionAsync(string descripcion, int? excluirId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> TienePersonasAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AgregarAsync(TipoPersona tipoPersona, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Eliminar(TipoPersona tipoPersona) { }
        public Task GuardarCambiosAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
