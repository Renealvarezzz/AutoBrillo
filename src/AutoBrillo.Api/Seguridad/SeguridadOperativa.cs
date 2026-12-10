using System.Security.Claims;
using AutoBrillo.Model.Reglas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace AutoBrillo.Api.Seguridad;

/// <summary>
/// Roles de la operación del lavadero.
/// Administrador: todo, incluidas anulaciones, comisiones y el ABM.
/// Supervisor: modifica lavados y reasigna funcionarios. No los registra (CA-8.1) ni abre la caja ni cobra al contado.
/// Caja: registra lavados y, junto con el Administrador, cobra al contado, abre, mueve y cierra la caja.
/// Stock: compras, inventario y la lectura de personas y productos que esas pantallas necesitan.
/// Funcionario: solo sus lavados y comisiones. No opera la caja ni registra lavados.
/// </summary>
public static class RolesAutoBrillo
{
    public const string Administrador = "Administrador";
    public const string Supervisor = "Supervisor";
    public const string Caja = "Caja";
    public const string Stock = "Stock";
    public const string Funcionario = "Funcionario";
    public const string AdminStock = "Administrador,Stock";
    public const string Operacion = "Administrador,Supervisor,Caja";
    public const string AdministracionCaja = "Administrador,Caja";
    public const string CuentasPorCobrar = "Administrador,Supervisor,Caja";
    public const string ReportesStock = "Administrador,Supervisor,Stock";
    public const string Reservas = "Administrador,Supervisor,Caja";
    public const string LecturaCatalogo = "Administrador,Supervisor,Caja,Stock";
}

public static class ExtensionesUsuario
{
    /// <summary>Claim con la persona vinculada al usuario. Lo agrega la API al validar el token; no viaja en la solicitud.</summary>
    public const string ClaimPersona = "id_persona";

    public static int IdUsuario(this ClaimsPrincipal usuario) =>
        int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new UnauthorizedAccessException();

    /// <summary>Persona del usuario autenticado, o null si la cuenta no está vinculada.</summary>
    public static int? IdPersona(this ClaimsPrincipal usuario) =>
        int.TryParse(usuario.FindFirstValue(ClaimPersona), out var id) && id > 0 ? id : null;
}

/// <summary>Convierte una ReglaNegocioException en 400 { mensaje } para que la web muestre el motivo.</summary>
public class FiltroReglasNegocio : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ReglaNegocioException error)
        {
            context.Result = new BadRequestObjectResult(new { mensaje = error.Message });
            context.ExceptionHandled = true;
            return;
        }

        var texto = context.Exception.InnerException?.Message ?? context.Exception.Message;
        if (context.Exception is DbUpdateException && (texto.Contains("22001", StringComparison.OrdinalIgnoreCase) || texto.Contains("too long", StringComparison.OrdinalIgnoreCase) || texto.Contains("character varying", StringComparison.OrdinalIgnoreCase)))
        {
            context.Result = new BadRequestObjectResult(new { mensaje = "Uno de los datos supera el largo permitido." });
            context.ExceptionHandled = true;
        }
    }
}

/// <summary>Límites de texto alineados con las columnas, para responder 400 en lugar de un error del servidor.</summary>
public static class ValidacionTexto
{
    public static string? Exceso(string? valor, int maximo, string campo) =>
        valor is not null && valor.Length > maximo ? $"El campo {campo} admite hasta {maximo} caracteres." : null;
}
