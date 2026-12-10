using System.Net;
using System.Net.Http.Json;

namespace AutoBrillo.Web.Servicios;

/// <summary>La API respondió 403. La pantalla lo muestra en lugar de una lista vacía.</summary>
public class AccesoDenegadoException(string mensaje) : Exception(mensaje);

/// <summary>No hubo respuesta del servidor. Los datos ya guardados siguen en la base.</summary>
public class SinConexionException() : Exception(MensajesConexion.Texto);

public static class MensajesConexion
{
    public const string Texto = "No hay conexión con el servidor. Los datos ya guardados siguen en el sistema. Volvé a intentar cuando vuelva la conexión.";
}

/// <summary>HTTP/JSON de vehículos, servicios, inventario y compras.</summary>
public class ServicioOperaciones(HttpClient http)
{
    public const string MensajeSinPermiso = "Tu usuario no tiene permiso para esta acción.";

    public async Task<T?> ObtenerAsync<T>(string url)
    {
        HttpResponseMessage respuesta;
        try { respuesta = await http.GetAsync(url); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { throw new SinConexionException(); }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.Forbidden)
                throw new AccesoDenegadoException(MensajeSinPermiso);
            if (!respuesta.IsSuccessStatusCode) return default;
            return await respuesta.Content.ReadFromJsonAsync<T>();
        }
    }

    public Task<string?> PostAsync(string url, object datos) => EnviarAsync(HttpMethod.Post, url, datos);

    public async Task<(string? Error, T? Dato)> PostLeerAsync<T>(string url, object datos)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(datos) };
        try
        {
            using var respuesta = await http.SendAsync(solicitud);
            if (respuesta.IsSuccessStatusCode)
            {
                if (respuesta.StatusCode == HttpStatusCode.NoContent) return (null, default);
                return (null, await respuesta.Content.ReadFromJsonAsync<T>());
            }

            return (await TextoErrorAsync(respuesta), default);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return (MensajesConexion.Texto, default);
        }
    }
    public Task<string?> PutAsync(string url, object datos) => EnviarAsync(HttpMethod.Put, url, datos);
    public Task<string?> PatchAsync(string url, object datos) => EnviarAsync(HttpMethod.Patch, url, datos);
    public Task<string?> DeleteAsync(string url) => EnviarAsync(HttpMethod.Delete, url, null);

    public async Task<string?> EnviarAsync(HttpMethod metodo, string url, object? datos)
    {
        using var solicitud = new HttpRequestMessage(metodo, url) { Content = datos is null ? null : JsonContent.Create(datos) };
        try
        {
            using var respuesta = await http.SendAsync(solicitud);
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
        return await TextoErrorAsync(respuesta);
    }

    private static async Task<string> TextoErrorAsync(HttpResponseMessage respuesta)
    {
        if (respuesta.StatusCode == HttpStatusCode.Forbidden) return MensajeSinPermiso;
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<ProblemaApi>();
            if (!string.IsNullOrWhiteSpace(problema?.Mensaje)) return problema.Mensaje;
            if (problema?.Errors is not null) return problema.Errors.Values.SelectMany(x => x).FirstOrDefault() ?? "No fue posible completar la operación.";
        }
        catch (Exception) { }
        return "No fue posible completar la operación. Revisá los datos e intentá de nuevo.";
    }

    private sealed class ProblemaApi
    {
        public string? Mensaje { get; set; }
        public Dictionary<string, string[]>? Errors { get; set; }
    }
}
