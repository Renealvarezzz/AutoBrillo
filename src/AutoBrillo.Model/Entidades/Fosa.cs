namespace AutoBrillo.Model.Entidades;

/// <summary>Fosa del lavadero. El número no se repite. Desactivarla no borra el historial.</summary>
public class Fosa
{
    public int Id_Fosas { get; set; }
    public int Numero { get; set; }
    public string Nombre { get; set; } = "";
    public bool Activa { get; set; } = true;
}
