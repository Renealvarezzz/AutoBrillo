using System.Globalization;

namespace AutoBrillo.Model.Reglas;

/// <summary>Error de una regla de negocio; la API lo devuelve como 400 con el mensaje.</summary>
public class ReglaNegocioException(string mensaje) : Exception(mensaje);

/// <summary>
/// Reglas puras del sprint 2. No consultan la base: compras, precios y consumo de insumos
/// las usan y los tests las cubren sin PostgreSQL.
/// </summary>
public static class ReglasNegocio
{
    public const string Entrada = "Entrada";
    public const string Salida = "Salida";
    public const string ClaseEntrada = "Entrada";
    public const string ClaseSalida = "Salida";
    public const string ClaseConsumo = "Consumo";
    public const string ClaseAjuste = "Ajuste";

    public static decimal CalcularComision(decimal importeVenta, decimal porcentaje, int participantes) =>
        RepartirComision(importeVenta, porcentaje, participantes)[0];

    /// <summary>
    /// Reparte la comisión en guaraníes enteros. El resto de la división
    /// se asigna de a un guaraní a las primeras partes, para que la suma cierre.
    /// </summary>
    public static IReadOnlyList<decimal> RepartirComision(decimal importeVenta, decimal porcentaje, int participantes)
    {
        ValidarImporte(importeVenta, "El importe de la venta");
        if (porcentaje < 0 || porcentaje > 100) throw new ReglaNegocioException("El porcentaje debe estar entre 0 y 100.");
        if (participantes <= 0) throw new ReglaNegocioException("El lavado debe tener al menos un funcionario participante.");
        var total = decimal.Round(importeVenta * porcentaje / 100m, 0, MidpointRounding.AwayFromZero);
        var baseParte = decimal.Truncate(total / participantes);
        var resto = (int)(total - baseParte * participantes);
        var partes = new decimal[participantes];
        for (var i = 0; i < participantes; i++)
            partes[i] = baseParte + (i < resto ? 1m : 0m);
        return partes;
    }

    /// <summary>Entero con punto de miles, como se muestran los guaraníes.</summary>
    public static string TextoEntero(decimal valor)
    {
        var cultura = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        cultura.NumberFormat.NumberGroupSeparator = ".";
        cultura.NumberFormat.NumberDecimalSeparator = ",";
        return decimal.Truncate(valor).ToString("#,0", cultura);
    }

    /// <summary>
    /// Base de la comisión: solo subtotales de servicios y adicionales.
    /// Los productos e insumos de la misma venta no se suman.
    /// </summary>
    public static decimal SumarBaseComision(IEnumerable<decimal> subtotalesServiciosYAdicionales)
    {
        var total = 0m;
        foreach (var subtotal in subtotalesServiciosYAdicionales)
        {
            ValidarImporte(subtotal, "El subtotal de un servicio");
            total += subtotal;
        }

        return total;
    }

    public const string IngresoCaja = "Ingreso";
    public const string EgresoCaja = "Egreso";
    public const string MovimientoVigente = "Vigente";
    public const string MovimientoAnulado = "Anulado";
    public const string CondicionContado = "Contado";
    public const string CondicionCredito = "Crédito";
    public const string VentaAnulada = "Anulada";

    /// <summary>Vacío o cero: el cliente no tiene crédito habilitado.</summary>
    public static bool CreditoHabilitado(decimal? limite) => limite is > 0;

    /// <summary>El límite es un entero no negativo, o vacío cuando no hay crédito.</summary>
    public static void ValidarLimiteCredito(decimal? limite)
    {
        if (limite is null) return;
        if (limite < 0 || limite != decimal.Truncate(limite.Value))
            throw new ReglaNegocioException("El límite de crédito debe ser un entero no negativo. Vacío significa que el cliente no tiene crédito.");
    }

    /// <summary>Deuda de las ventas a crédito no anuladas: total menos lo pagado.</summary>
    public static decimal DeudaPendiente(IEnumerable<(string Condicion, string Estado, decimal Total, decimal Pagado)> ventas)
    {
        var deuda = 0m;
        foreach (var venta in ventas)
        {
            if (venta.Condicion != CondicionCredito || venta.Estado == VentaAnulada) continue;
            ValidarImporte(venta.Total, "El total de la venta");
            ValidarImporte(venta.Pagado, "Lo pagado");
            if (venta.Pagado > venta.Total) throw new ReglaNegocioException("Lo pagado no puede superar el total de la venta.");
            deuda += venta.Total - venta.Pagado;
        }

        return deuda;
    }

    /// <summary>Límite menos la deuda pendiente. Sin crédito habilitado, el disponible es cero.</summary>
    public static decimal CreditoDisponible(decimal? limite, decimal deudaPendiente)
    {
        ValidarLimiteCredito(limite);
        ValidarImporte(deudaPendiente, "La deuda pendiente");
        return CreditoHabilitado(limite) ? limite!.Value - deudaPendiente : 0m;
    }

    /// <summary>Una venta a crédito exige cliente activo y no puede superar el límite.</summary>
    public static void ValidarVentaACredito(bool clienteActivoRegistrado, decimal? limite, decimal deudaPendiente, decimal totalVenta)
    {
        if (!clienteActivoRegistrado)
            throw new ReglaNegocioException("Una venta a crédito exige un cliente registrado y activo.");
        ValidarImporte(totalVenta, "El total de la venta");
        var disponible = CreditoDisponible(limite, deudaPendiente);
        if (!CreditoHabilitado(limite))
            throw new ReglaNegocioException("El cliente no tiene crédito habilitado.");
        if (deudaPendiente + totalVenta > limite)
            throw new ReglaNegocioException($"La venta supera el crédito disponible: hay {TextoEntero(disponible)} y el total es {TextoEntero(totalVenta)}.");
    }

    /// <summary>Saldo de caja: monto inicial más ingresos menos egresos.</summary>
    public static decimal CalcularSaldoCaja(decimal montoInicial, IEnumerable<(string Tipo, decimal Importe)> movimientos)
    {
        ValidarImporte(montoInicial, "El monto inicial");
        var saldo = montoInicial;
        foreach (var (tipo, importe) in movimientos)
        {
            if (importe <= 0 || importe != decimal.Truncate(importe))
                throw new ReglaNegocioException("El importe del movimiento debe ser un entero mayor a cero.");
            saldo += tipo switch
            {
                IngresoCaja => importe,
                EgresoCaja => -importe,
                _ => throw new ReglaNegocioException("El tipo de movimiento debe ser Ingreso o Egreso.")
            };
        }

        return saldo;
    }

    /// <summary>
    /// Desglose por medio. El monto inicial entra como efectivo:
    /// es el dinero con el que se abre el cajón.
    /// </summary>
    public static IReadOnlyList<(string Medio, decimal Saldo)> CalcularSaldoPorMedio(decimal montoInicial, IEnumerable<(string Tipo, string Medio, decimal Importe)> movimientos)
    {
        ValidarImporte(montoInicial, "El monto inicial");
        var saldos = new Dictionary<string, decimal> { ["Efectivo"] = montoInicial, ["Débito"] = 0m, ["Crédito"] = 0m };
        foreach (var (tipo, medio, importe) in movimientos)
        {
            if (!saldos.ContainsKey(medio)) throw new ReglaNegocioException("Medio de pago inválido.");
            if (importe <= 0 || importe != decimal.Truncate(importe))
                throw new ReglaNegocioException("El importe del movimiento debe ser un entero mayor a cero.");
            saldos[medio] += tipo switch
            {
                IngresoCaja => importe,
                EgresoCaja => -importe,
                _ => throw new ReglaNegocioException("El tipo de movimiento debe ser Ingreso o Egreso.")
            };
        }

        return new[] { "Efectivo", "Débito", "Crédito" }.Select(medio => (medio, saldos[medio])).ToList();
    }

    /// <summary>
    /// Entrada de compra o de anulación, salida de venta, consumo de lavado o de servicio, y el resto es ajuste.
    /// </summary>
    public static string ClasificarMovimientoStock(string tipo, string? origen)
    {
        var texto = origen?.Trim() ?? "";
        if (texto.Equals("Lavado", StringComparison.OrdinalIgnoreCase) || texto.Equals("Consumo servicio", StringComparison.OrdinalIgnoreCase))
            return ClaseConsumo;
        if (texto.Equals("Ajuste", StringComparison.OrdinalIgnoreCase)
            || texto.StartsWith("Ajuste ", StringComparison.OrdinalIgnoreCase)
            || texto.Equals("Consumo interno", StringComparison.OrdinalIgnoreCase))
            return ClaseAjuste;
        return tipo switch
        {
            Entrada => ClaseEntrada,
            Salida => ClaseSalida,
            _ => throw new ReglaNegocioException("El tipo de movimiento debe ser Entrada o Salida.")
        };
    }

    /// <summary>Suma las cantidades de cada clase. Cada movimiento entra en una sola.</summary>
    public static (decimal Entradas, decimal Salidas, decimal Consumos, decimal Ajustes) SumarClasesStock(IEnumerable<(string Tipo, string Origen, decimal Cantidad)> movimientos)
    {
        decimal entradas = 0, salidas = 0, consumos = 0, ajustes = 0;
        foreach (var (tipo, origen, cantidad) in movimientos)
        {
            if (cantidad <= 0 || cantidad != decimal.Truncate(cantidad))
                throw new ReglaNegocioException("La cantidad del movimiento debe ser un entero mayor a cero.");
            switch (ClasificarMovimientoStock(tipo, origen))
            {
                case ClaseEntrada: entradas += cantidad; break;
                case ClaseSalida: salidas += cantidad; break;
                case ClaseConsumo: consumos += cantidad; break;
                default: ajustes += cantidad; break;
            }
        }

        return (entradas, salidas, consumos, ajustes);
    }

    /// <summary>
    /// Saldo de la caja y totales por medio. Los movimientos anulados no entran.
    /// El monto inicial no es un ingreso: suma al saldo y queda aparte.
    /// </summary>
    public static (decimal Saldo, IReadOnlyList<(string Medio, decimal Ingresos, decimal Egresos)> Medios) ResumirCaja(
        decimal montoInicial,
        IEnumerable<(string Tipo, string Medio, decimal Importe, bool Anulado)> movimientos)
    {
        var vigentes = movimientos.Where(m => !m.Anulado).Select(m => (m.Tipo, m.Medio, m.Importe)).ToList();
        var saldo = CalcularSaldoCaja(montoInicial, vigentes.Select(m => (m.Tipo, m.Importe)));
        var medios = new[] { "Efectivo", "Débito", "Crédito" }.Select(medio =>
        {
            var delMedio = vigentes.Where(m => m.Medio == medio);
            return (medio, delMedio.Where(m => m.Tipo == IngresoCaja).Sum(m => m.Importe), delMedio.Where(m => m.Tipo == EgresoCaja).Sum(m => m.Importe));
        }).ToList();
        return (saldo, medios);
    }

    /// <summary>Un lavado se puede asociar a una venta si está registrado o terminado y no tiene otra venta activa.</summary>
    public static bool LavadoDisponibleParaVenta(string? estado, bool tieneVentaActiva) =>
        estado is "Registrado" or "Terminado" && !tieneVentaActiva;

    /// <summary>Quita espacios y pasa la patente a mayúsculas antes de comprobar si ya existe.</summary>
    public static string NormalizarPatente(string? patente)
    {
        if (string.IsNullOrWhiteSpace(patente)) return string.Empty;
        var compacta = new string(patente.Where(c => !char.IsWhiteSpace(c)).ToArray());
        return compacta.ToUpperInvariant();
    }

    /// <summary>RN-008: el precio del lavado es el del tipo de vehículo más los adicionales elegidos.</summary>
    public static decimal CalcularPrecioLavado(decimal precioBaseTipoVehiculo, IEnumerable<decimal> preciosAdicionales)
    {
        ValidarImporte(precioBaseTipoVehiculo, "El precio base");
        var total = precioBaseTipoVehiculo;
        foreach (var precio in preciosAdicionales)
        {
            ValidarImporte(precio, "El precio de un adicional");
            total += precio;
        }

        return total;
    }

    /// <summary>
    /// RN-014: junta las cantidades configuradas del mismo insumo.
    /// El stock se descuenta después con <see cref="AplicarMovimiento"/> por cada insumo.
    /// </summary>
    public static List<(int IdInsumo, decimal Cantidad)> ConsolidarConsumo(IEnumerable<(int IdInsumo, decimal Cantidad)> lineas)
    {
        var grupos = new Dictionary<int, decimal>();
        foreach (var (idInsumo, cantidad) in lineas)
        {
            if (idInsumo <= 0) throw new ReglaNegocioException("El insumo configurado no es válido.");
            ValidarCantidad(cantidad);
            grupos[idInsumo] = grupos.GetValueOrDefault(idInsumo) + cantidad;
        }

        return grupos.Select(x => (x.Key, x.Value)).ToList();
    }

    /// <summary>Devuelve el stock resultante de una entrada o salida. No permite stock negativo ni fracciones.</summary>
    public static decimal AplicarMovimiento(decimal stockActual, string tipo, decimal cantidad, string? producto = null)
    {
        ValidarCantidad(cantidad);
        var resultado = tipo switch
        {
            Entrada => stockActual + cantidad,
            Salida => stockActual - cantidad,
            _ => throw new ReglaNegocioException("El tipo de movimiento debe ser Entrada o Salida.")
        };
        if (resultado < 0)
        {
            var quien = string.IsNullOrWhiteSpace(producto) ? "Stock insuficiente" : $"Stock insuficiente de «{producto.Trim()}»";
            throw new ReglaNegocioException($"{quien}: hay {TextoEntero(stockActual)} y se pidieron {TextoEntero(cantidad)}.");
        }
        return resultado;
    }

    /// <summary>Una compra anulada saca del stock la misma cantidad que había ingresado.</summary>
    public static decimal RevertirEntradaDeCompra(decimal stockActual, decimal cantidadComprada) =>
        AplicarMovimiento(stockActual, Salida, cantidadComprada);

    private static void ValidarCantidad(decimal cantidad)
    {
        if (cantidad <= 0 || cantidad != decimal.Truncate(cantidad))
            throw new ReglaNegocioException("La cantidad debe ser un número entero mayor a cero.");
    }

    private static void ValidarImporte(decimal importe, string nombre)
    {
        if (importe < 0 || importe != decimal.Truncate(importe))
            throw new ReglaNegocioException($"{nombre} debe ser un entero no negativo.");
    }
}
