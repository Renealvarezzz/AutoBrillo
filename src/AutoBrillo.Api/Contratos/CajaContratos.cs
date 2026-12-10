namespace AutoBrillo.Api.Contratos;

public record AbrirCajaRequest(decimal MontoInicial);
public record MovimientoCajaRequest(string Tipo, string Concepto, decimal Importe, string MedioPago);
public record SaldoMedioResponse(string Medio, decimal Saldo);
public record MovimientoCajaResponse(DateTime Fecha, string Tipo, string Concepto, decimal Importe, string MedioPago, string Usuario, int Id_Cajas_Movimientos, string Estado, bool Manual, string? MotivoAnulacion, string? UsuarioAnulacion);
public record CajaAbiertaResponse(int Id_Cajas, decimal MontoInicial, DateTime FechaApertura, string Usuario, decimal Saldo, List<SaldoMedioResponse> Saldos, List<MovimientoCajaResponse> Movimientos);
public record CajaCerradaResponse(int Id_Cajas, decimal MontoInicial, decimal? SaldoCierre, DateTime FechaApertura, DateTime? FechaCierre, string UsuarioApertura, string? UsuarioCierre, List<MovimientoCajaResponse> Movimientos);
public record EstadoCajaResponse(CajaAbiertaResponse? Abierta, List<CajaCerradaResponse> Cerradas);
