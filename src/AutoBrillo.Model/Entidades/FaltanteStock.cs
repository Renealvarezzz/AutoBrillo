namespace AutoBrillo.Model.Entidades;

/// <summary>
/// Faltante de un insumo al terminar un lavado. El lavado se termina igual
/// y el stock no queda negativo: se descuenta solo lo disponible.
/// </summary>
public class FaltanteStock
{
    public int Id_Faltantes_Stock { get; set; }
    public int Id_Productos { get; set; }
    public Producto? Producto { get; set; }
    public int Id_Lavados { get; set; }
    public int? Id_Servicios { get; set; }
    public Producto? Servicio { get; set; }
    public decimal CantidadPedida { get; set; }
    public decimal CantidadDescontada { get; set; }
    public decimal CantidadFaltante { get; set; }
    public DateTime Fecha { get; set; }
    public int Id_Usuarios { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public string? Observacion { get; set; }
}
