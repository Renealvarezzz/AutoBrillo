namespace AutoBrillo.Web.Servicios;
public class LavadoSprintDto
{
    public int Id_Lavados { get; set; } public int Id_Vehiculos { get; set; } public string Vehiculo { get; set; } = ""; public string Cliente { get; set; } = "";
    public int Sector { get; set; } public int Id_Fosas { get; set; } public string Fosa { get; set; } = ""; public DateTime Fecha { get; set; } public string Estado { get; set; } = ""; public string? MotivoAnulacion { get; set; } public string? UsuarioAnulacion { get; set; } public bool TieneVentaActiva { get; set; } public int? Id_Reservas { get; set; }
    public List<ParticipanteSprintDto> Participantes { get; set; } = []; public List<ServicioLavadoSprintDto> Servicios { get; set; } = [];
}
public class ParticipanteSprintDto { public int Id_Personas { get; set; } public string Nombre { get; set; } = ""; }
public class ServicioLavadoSprintDto { public int Id_Productos { get; set; } public string Producto { get; set; } = ""; public decimal PrecioAplicado { get; set; } public bool EsAdicional { get; set; } }
public class VentaSprintDto
{
    public int Id_Ventas { get; set; } public int? Id_Lavados { get; set; } public int? Id_Personas { get; set; } public string? Cliente { get; set; } public DateTime Fecha { get; set; } public string Condicion { get; set; } = ""; public string Usuario { get; set; } = "";
    public decimal Total { get; set; } public decimal Cobrado { get; set; } public string Estado { get; set; } = ""; public string? MotivoAnulacion { get; set; } public string? UsuarioAnulacion { get; set; }
    public List<LineaDto> Detalles { get; set; } = [];
}
public class ComisionesSprintDto { public decimal Porcentaje { get; set; } public List<ComisionSprintDto> Items { get; set; } = []; }
public class ComisionSprintDto { public int Id_Ventas { get; set; } public string Funcionario { get; set; } = ""; public decimal PorcentajeAplicado { get; set; } public decimal Importe { get; set; } public bool Anulada { get; set; } }
public class MiActividadDto
{
    public bool Vinculado { get; set; }
    public string? Mensaje { get; set; }
    public decimal Total { get; set; }
    public List<MiLavadoDto> Lavados { get; set; } = [];
    public List<MiComisionDto> Comisiones { get; set; } = [];
}
public class MiLavadoDto { public DateTime Fecha { get; set; } public string Vehiculo { get; set; } = ""; public string Servicios { get; set; } = ""; public string Estado { get; set; } = ""; }
public class MiComisionDto { public int Id_Ventas { get; set; } public decimal PorcentajeAplicado { get; set; } public decimal Importe { get; set; } public bool Anulada { get; set; } }
public class EstadoCajaDto { public CajaAbiertaDto? Abierta { get; set; } public List<CajaCerradaDto> Cerradas { get; set; } = []; }
public class CajaAbiertaDto
{
    public decimal MontoInicial { get; set; } public DateTime FechaApertura { get; set; } public string Usuario { get; set; } = "";
    public decimal Saldo { get; set; } public List<SaldoMedioDto> Saldos { get; set; } = []; public List<MovimientoCajaDto> Movimientos { get; set; } = [];
}
public class SaldoMedioDto { public string Medio { get; set; } = ""; public decimal Saldo { get; set; } }
public class MovimientoCajaDto
{
    public DateTime Fecha { get; set; }
    public string Tipo { get; set; } = "";
    public string Concepto { get; set; } = "";
    public decimal Importe { get; set; }
    public string MedioPago { get; set; } = "";
    public string Usuario { get; set; } = "";
    public int Id_Cajas_Movimientos { get; set; }
    public string Estado { get; set; } = "Vigente";
    public bool Manual { get; set; }
    public string? MotivoAnulacion { get; set; }
    public string? UsuarioAnulacion { get; set; }
}
public class ReporteStockDto
{
    public List<LineaStockDto> Productos { get; set; } = [];
    public List<FaltanteReporteDto> Faltantes { get; set; } = [];
}
public class LineaStockDto
{
    public int Id_Productos { get; set; }
    public string Producto { get; set; } = "";
    public decimal Existencia { get; set; }
    public decimal Entradas { get; set; }
    public decimal Salidas { get; set; }
    public decimal Consumos { get; set; }
    public decimal Ajustes { get; set; }
}
public class FaltanteReporteDto
{
    public string Producto { get; set; } = "";
    public int Id_Lavados { get; set; }
    public decimal CantidadFaltante { get; set; }
    public DateTime Fecha { get; set; }
}
public class ReporteCajaDto
{
    public List<CajaReporteDto> Cajas { get; set; } = [];
    public List<MedioReporteDto> Totales { get; set; } = [];
}
public class CajaReporteDto
{
    public int Id_Cajas { get; set; }
    public DateTime FechaApertura { get; set; }
    public DateTime? FechaCierre { get; set; }
    public string Estado { get; set; } = "";
    public decimal MontoInicial { get; set; }
    public decimal Saldo { get; set; }
    public List<MedioReporteDto> Medios { get; set; } = [];
}
public class MedioReporteDto
{
    public string Medio { get; set; } = "";
    public decimal Ingresos { get; set; }
    public decimal Egresos { get; set; }
}
public class FosaDto
{
    public int Id_Fosas { get; set; }
    public int Numero { get; set; }
    public string Nombre { get; set; } = "";
    public bool Activa { get; set; }
}
public class AnulacionDto
{
    public string Tipo { get; set; } = "";
    public string Referencia { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Usuario { get; set; } = "";
    public string Motivo { get; set; } = "";
}
public class CajaCerradaDto { public int Id_Cajas { get; set; } public decimal MontoInicial { get; set; } public decimal? SaldoCierre { get; set; } public DateTime FechaApertura { get; set; } public DateTime? FechaCierre { get; set; } public string UsuarioApertura { get; set; } = ""; public string? UsuarioCierre { get; set; } public List<MovimientoCajaDto> Movimientos { get; set; } = []; }
public class AgendaDto { public DateTime Ahora { get; set; } public List<ReservaDto> Reservas { get; set; } = []; }
public class CuentasPorCobrarDto
{
    public List<ClienteCreditoDto> Clientes { get; set; } = [];
    public List<VentaCreditoDto> Ventas { get; set; } = [];
}
public class ClienteCreditoDto
{
    public int Id_Personas { get; set; }
    public string Nombre { get; set; } = "";
    public bool Activo { get; set; }
    public decimal? LimiteCredito { get; set; }
    public decimal Deuda { get; set; }
    public decimal Disponible { get; set; }
}
public class VentaCreditoDto
{
    public int Id_Ventas { get; set; }
    public int Id_Personas { get; set; }
    public string Cliente { get; set; } = "";
    public DateTime Fecha { get; set; }
    public decimal Total { get; set; }
    public decimal Pagado { get; set; }
    public decimal Saldo { get; set; }
    public string Estado { get; set; } = "";
}
public class ReservaDto
{
    public int Id_Reservas { get; set; } public int Id_Personas { get; set; } public string Cliente { get; set; } = "";
    public int Id_Vehiculos { get; set; } public string Vehiculo { get; set; } = ""; public int Sector { get; set; } public int Id_Fosas { get; set; } public string Fosa { get; set; } = "";
    public DateTime Fecha { get; set; } public string Estado { get; set; } = ""; public int? Id_Lavados { get; set; }
}
