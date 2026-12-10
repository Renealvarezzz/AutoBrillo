namespace AutoBrillo.Api.Contratos;

public record LavadoRequest(int Id_Vehiculos, int Sector, DateTime Fecha, List<int> Id_Servicios, List<int> Id_Adicionales, List<int> Id_Participantes, int? Id_Reservas = null, int? Id_Fosas = null);
public record ReservaRequest(int Id_Personas, int Id_Vehiculos, int Sector, DateTime Fecha, int? Id_Fosas = null);
public record VentaLineaRequest(int Id_Productos, decimal Cantidad);
public record VentaRequest(int? Id_Lavados, string Condicion, List<VentaLineaRequest> Detalles, int? Id_Personas = null);
public record CobroRequest(string MedioPago, decimal Importe);
public record ConfiguracionComisionRequest(decimal Porcentaje);
