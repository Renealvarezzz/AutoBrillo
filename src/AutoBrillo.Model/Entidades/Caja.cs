namespace AutoBrillo.Model.Entidades;

/// <summary>Turno de caja. Solo puede haber una fila con estado Abierta.</summary>
public class Caja
{
    public int Id_Cajas { get; set; }
    public decimal MontoInicial { get; set; }
    public DateTime FechaApertura { get; set; }
    public int Id_Usuarios_Apertura { get; set; }
    public Usuario? UsuarioApertura { get; set; }
    public decimal? SaldoCierre { get; set; }
    public DateTime? FechaCierre { get; set; }
    public int? Id_Usuarios_Cierre { get; set; }
    public Usuario? UsuarioCierre { get; set; }
    public string Estado { get; set; } = "Abierta";
    public List<CajaMovimiento> Movimientos { get; set; } = [];
}

/// <summary>Ingreso o egreso de la caja. El medio de pago queda en el movimiento.</summary>
public class CajaMovimiento
{
    public int Id_Cajas_Movimientos { get; set; }
    public int Id_Cajas { get; set; }
    public DateTime Fecha { get; set; }
    public string Tipo { get; set; } = "Ingreso";
    public string Concepto { get; set; } = "";
    public decimal Importe { get; set; }
    public string MedioPago { get; set; } = "Efectivo";
    public int Id_Usuarios { get; set; }
    public Usuario? Usuario { get; set; }
    public int? Id_Cobros { get; set; }
    public int? Id_Ventas { get; set; }
    public string Estado { get; set; } = "Vigente";
    public DateTime? FechaAnulacion { get; set; }
    public int? Id_Usuarios_Anulacion { get; set; }
    public Usuario? UsuarioAnulacion { get; set; }
    public string? MotivoAnulacion { get; set; }

    /// <summary>Lo cargó una persona en la caja. Un cobro o una compensación no se anulan por acá.</summary>
    public bool Manual => Id_Cobros is null && Id_Ventas is null;
}
