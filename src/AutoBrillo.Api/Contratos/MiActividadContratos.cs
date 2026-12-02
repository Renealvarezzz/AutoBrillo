namespace AutoBrillo.Api.Contratos;

public record MiLavadoResponse(DateTime Fecha, string Vehiculo, string Servicios, string Estado);

public record MiComisionResponse(int Id_Ventas, decimal PorcentajeAplicado, decimal Importe, bool Anulada);

public record MiActividadResponse(
    bool Vinculado,
    string? Mensaje,
    decimal Total,
    List<MiLavadoResponse> Lavados,
    List<MiComisionResponse> Comisiones);
