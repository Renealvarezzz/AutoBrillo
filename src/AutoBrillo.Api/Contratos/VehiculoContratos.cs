using System.ComponentModel.DataAnnotations;

namespace AutoBrillo.Api.Contratos;

public class VehiculoRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un cliente.")]
    public int Id_Personas { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un tipo de vehículo.")]
    public int Id_Tipos_Vehiculos { get; set; }

    [Required(ErrorMessage = "La patente es obligatoria."), StringLength(20, ErrorMessage = "La patente admite hasta 20 caracteres.")]
    public string Patente { get; set; } = string.Empty;

    [StringLength(80, ErrorMessage = "La marca admite hasta 80 caracteres.")]
    public string? Marca { get; set; }

    [StringLength(80, ErrorMessage = "El modelo admite hasta 80 caracteres.")]
    public string? Modelo { get; set; }

    [StringLength(40, ErrorMessage = "El color admite hasta 40 caracteres.")]
    public string? Color { get; set; }

    public bool Activo { get; set; } = true;
}

public record EstadoVehiculoRequest(bool Activo);
