using System.Net;
using System.Net.Http.Json;

namespace AutoBrillo.Web.Servicios;

/// <summary>Comunicación HTTP/JSON de los ABM de Roles y Usuarios con AutoBrillo.Api.</summary>
public class ServicioGestion(HttpClient http)
{
    public Task<List<RolDto>?> ObtenerRolesAsync() => ObtenerAsync<List<RolDto>>("api/roles");
    public Task<List<UsuarioDto>?> ObtenerUsuariosAsync() => ObtenerAsync<List<UsuarioDto>>("api/usuarios");
    public Task<List<PersonaDto>?> ObtenerPersonasAsync() => ObtenerAsync<List<PersonaDto>>("api/personas");
    public Task<List<TipoPersonaDto>?> ObtenerTiposPersonasAsync() => ObtenerAsync<List<TipoPersonaDto>>("api/tipos-personas");
    public Task<List<ProductoDto>?> ObtenerProductosAsync() => ObtenerAsync<List<ProductoDto>>("api/productos");
    public Task<List<TipoProductoDto>?> ObtenerTiposProductosAsync() => ObtenerAsync<List<TipoProductoDto>>("api/tipos-productos");

    private async Task<T?> ObtenerAsync<T>(string url)
    {
        HttpResponseMessage respuesta;
        try { respuesta = await http.GetAsync(url); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { throw new SinConexionException(); }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.Forbidden)
                throw new AccesoDenegadoException(ServicioOperaciones.MensajeSinPermiso);
            if (!respuesta.IsSuccessStatusCode) return default;
            return await respuesta.Content.ReadFromJsonAsync<T>();
        }
    }

    public Task<string?> GuardarRolAsync(RolDto rol) => Proteger(() => rol.Id_Roles == 0
        ? http.PostAsJsonAsync("api/roles", new { descripcion = rol.Descripcion })
        : http.PutAsJsonAsync($"api/roles/{rol.Id_Roles}", new { descripcion = rol.Descripcion }));

    public Task<string?> EliminarRolAsync(int id) => Proteger(() => http.DeleteAsync($"api/roles/{id}"));

    public async Task<string?> GuardarUsuarioAsync(UsuarioEdicionDto usuario)
    {
        var datos = new { nombre = usuario.Nombre, password = usuario.Password, id_Roles = usuario.Id_Roles, id_Personas = usuario.Id_Personas };
        return await Proteger(() => usuario.Id_Usuarios == 0
            ? http.PostAsJsonAsync("api/usuarios", datos)
            : http.PutAsJsonAsync($"api/usuarios/{usuario.Id_Usuarios}", datos));
    }

    public Task<string?> EliminarUsuarioAsync(int id) => Proteger(() => http.DeleteAsync($"api/usuarios/{id}"));

    public Task<string?> CambiarEstadoUsuarioAsync(int id, bool activo) =>
        Proteger(() => http.PatchAsJsonAsync($"api/usuarios/{id}/estado", new { activo }));

    public async Task<string?> GuardarPersonaAsync(PersonaEdicionDto persona)
    {
        var datos = new { nombre = persona.Nombre, documento = persona.Documento, telefono = persona.Telefono, id_Tipos_Personas = persona.Id_Tipos_Personas, limiteCredito = persona.LimiteCredito };
        return await Proteger(() => persona.Id_Personas == 0
            ? http.PostAsJsonAsync("api/personas", datos)
            : http.PutAsJsonAsync($"api/personas/{persona.Id_Personas}", datos));
    }

    public Task<string?> CambiarEstadoPersonaAsync(int id, bool activo) =>
        Proteger(() => http.PatchAsJsonAsync($"api/personas/{id}/estado", new { activo }));

    public Task<string?> EliminarPersonaAsync(int id) => Proteger(() => http.DeleteAsync($"api/personas/{id}"));

    public async Task<string?> GuardarTipoPersonaAsync(TipoPersonaDto tipo)
    {
        return await Proteger(() => tipo.Id_Tipos_Personas == 0
            ? http.PostAsJsonAsync("api/tipos-personas", new { descripcion = tipo.Descripcion })
            : http.PutAsJsonAsync($"api/tipos-personas/{tipo.Id_Tipos_Personas}", new { descripcion = tipo.Descripcion }));
    }

    public Task<string?> EliminarTipoPersonaAsync(int id) => Proteger(() => http.DeleteAsync($"api/tipos-personas/{id}"));

    public async Task<string?> GuardarProductoAsync(ProductoEdicionDto producto)
    {
        var datos = new { descripcion = producto.Descripcion, precioDeCosto = producto.PrecioDeCosto, precioDeVenta = producto.PrecioDeVenta, stockActual = producto.StockActual, id_Tipos_Productos = producto.Id_Tipos_Productos };
        return await Proteger(() => producto.Id_Productos == 0 ? http.PostAsJsonAsync("api/productos", datos) : http.PutAsJsonAsync($"api/productos/{producto.Id_Productos}", datos));
    }

    public Task<string?> CambiarEstadoProductoAsync(int id, bool activo) => Proteger(() => http.PatchAsJsonAsync($"api/productos/{id}/estado", new { activo }));
    public Task<string?> EliminarProductoAsync(int id) => Proteger(() => http.DeleteAsync($"api/productos/{id}"));

    public async Task<string?> GuardarTipoProductoAsync(TipoProductoDto tipo)
    {
        return await Proteger(() => tipo.Id_Tipos_Productos == 0 ? http.PostAsJsonAsync("api/tipos-productos", new { descripcion = tipo.Descripcion }) : http.PutAsJsonAsync($"api/tipos-productos/{tipo.Id_Tipos_Productos}", new { descripcion = tipo.Descripcion }));
    }

    public Task<string?> EliminarTipoProductoAsync(int id) => Proteger(() => http.DeleteAsync($"api/tipos-productos/{id}"));

    private async Task<string?> Proteger(Func<Task<HttpResponseMessage>> envio)
    {
        try
        {
            using var respuesta = await envio();
            return await LeerErrorAsync(respuesta);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return MensajesConexion.Texto;
        }
    }

    private static async Task<string?> LeerErrorAsync(HttpResponseMessage respuesta)
    {
        if (respuesta.IsSuccessStatusCode) return null;
        if (respuesta.StatusCode == HttpStatusCode.Forbidden) return ServicioOperaciones.MensajeSinPermiso;
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<ProblemaApi>();
            if (!string.IsNullOrWhiteSpace(problema?.Mensaje)) return problema.Mensaje;
            if (problema?.Errors is not null)
                return problema.Errors.Values.SelectMany(x => x).FirstOrDefault() ?? "No fue posible completar la operación.";
        }
        catch (System.Text.Json.JsonException) { }
        return "No fue posible completar la operación. Revisá los datos e intentá de nuevo.";
    }

    private sealed class ProblemaApi
    {
        public string? Mensaje { get; set; }
        public Dictionary<string, string[]>? Errors { get; set; }
    }
}

public class RolDto
{
    public int Id_Roles { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public record UsuarioDto(int Id_Usuarios, string Nombre, List<int> Id_Roles, List<string> Roles, bool Activo = true, int? Id_Personas = null, string? Persona = null);
public class PersonaDto
{
    public int Id_Personas { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Documento { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public bool Activo { get; set; }
    public decimal? LimiteCredito { get; set; }
    public List<int> Id_Tipos_Personas { get; set; } = [];
    public List<string> Tipos { get; set; } = [];
}

public class PersonaEdicionDto
{
    public int Id_Personas { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Documento { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public decimal? LimiteCredito { get; set; }
    public List<int> Id_Tipos_Personas { get; set; } = [];
}

public class TipoPersonaDto
{
    public int Id_Tipos_Personas { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public class TipoProductoDto
{
    public int Id_Tipos_Productos { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public class ProductoDto
{
    public int Id_Productos { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public decimal PrecioDeCosto { get; set; }
    public decimal PrecioDeVenta { get; set; }
    public bool Activo { get; set; }
    public decimal StockActual { get; set; }
    public List<int> Id_Tipos_Productos { get; set; } = [];
    public List<string> Tipos { get; set; } = [];
}

public class ProductoEdicionDto
{
    public int Id_Productos { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public decimal PrecioDeCosto { get; set; }
    public decimal PrecioDeVenta { get; set; }
    public decimal StockActual { get; set; }
    public List<int> Id_Tipos_Productos { get; set; } = [];
}

public class UsuarioEdicionDto
{
    public int Id_Usuarios { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public List<int> Id_Roles { get; set; } = [];
    public int? Id_Personas { get; set; }
}
