namespace AutoBrillo.Model.Entidades;

/// <summary>Turno de una hora en un sector. No se borra: pasa a atendida o a «No se presentó».</summary>
public class Reserva
{
    public int Id_Reservas { get; set; }
    public int Id_Personas { get; set; }
    public Persona? Cliente { get; set; }
    public int Id_Vehiculos { get; set; }
    public Vehiculo? Vehiculo { get; set; }
    public int Sector { get; set; }
    public int Id_Fosas { get; set; }
    public Fosa? Fosa { get; set; }
    public DateTime Fecha { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public int Id_Usuarios { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime? FechaAtencion { get; set; }
}
