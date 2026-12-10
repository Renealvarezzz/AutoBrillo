using AutoBrillo.Model.Entidades;
using AutoBrillo.Model.Reglas;
using AutoBrillo.Repository.Datos;
using Microsoft.EntityFrameworkCore;

namespace AutoBrillo.Repository.Repositorios;

public interface IRepositorioFosas
{
    Task<List<Fosa>> ObtenerAsync(CancellationToken ct);
    Task<Fosa> AgregarAsync(int numero, string nombre, CancellationToken ct);
    Task<Fosa> ActualizarAsync(int id, string nombre, bool activa, CancellationToken ct);
}

public class RepositorioFosas(AutoBrilloDbContext db) : IRepositorioFosas
{
    public Task<List<Fosa>> ObtenerAsync(CancellationToken ct) =>
        db.Fosas.AsNoTracking().OrderBy(f => f.Numero).ToListAsync(ct);

    public async Task<Fosa> AgregarAsync(int numero, string nombre, CancellationToken ct)
    {
        var texto = Validar(numero, nombre);
        if (await db.Fosas.AnyAsync(f => f.Numero == numero, ct))
            throw new ReglaNegocioException("Ya existe una fosa con ese número.");
        var fosa = new Fosa { Numero = numero, Nombre = texto, Activa = true };
        db.Fosas.Add(fosa);
        await db.SaveChangesAsync(ct);
        return fosa;
    }

    public async Task<Fosa> ActualizarAsync(int id, string nombre, bool activa, CancellationToken ct)
    {
        var fosa = await db.Fosas.FirstOrDefaultAsync(f => f.Id_Fosas == id, ct)
            ?? throw new ReglaNegocioException("Fosa no encontrada.");
        var texto = Validar(fosa.Numero, nombre);
        if (fosa.Activa && !activa)
            await AsegurarQueSePuedeDesactivarAsync(fosa, ct);
        fosa.Nombre = texto;
        fosa.Activa = activa;
        await db.SaveChangesAsync(ct);
        return fosa;
    }

    private async Task AsegurarQueSePuedeDesactivarAsync(Fosa fosa, CancellationToken ct)
    {
        var lavado = await db.Lavados.AnyAsync(l => l.Estado == "Registrado" && (l.Id_Fosas == fosa.Id_Fosas || l.Sector == fosa.Numero), ct);
        if (lavado) throw new ReglaNegocioException("No se puede desactivar: hay un lavado registrado en esa fosa.");
        var ahora = ServicioOperativo.Ahora();
        var reserva = await db.Reservas.AnyAsync(r =>
            (r.Id_Fosas == fosa.Id_Fosas || r.Sector == fosa.Numero)
            && r.Fecha >= ahora
            && (r.Estado == ReglasReservas.Pendiente || r.Estado == ReglasReservas.Atendida), ct);
        if (reserva) throw new ReglaNegocioException("No se puede desactivar: hay una reserva futura en esa fosa.");
    }

    private static string Validar(int numero, string? nombre)
    {
        if (numero <= 0) throw new ReglaNegocioException("El número de la fosa debe ser mayor a cero.");
        var texto = nombre?.Trim() ?? "";
        if (texto.Length < 3) throw new ReglaNegocioException("Indicá el nombre de la fosa.");
        return texto.Length > 80 ? texto[..80] : texto;
    }
}
