namespace AutoBrillo.Model.Reglas;

/// <summary>
/// Turnos de una hora y la tolerancia de llegada.
/// La hora de referencia la pasa el llamador: en la API es <c>ServicioOperativo.Ahora</c>.
/// </summary>
public static class ReglasReservas
{
    public static readonly TimeSpan Duracion = TimeSpan.FromHours(1);
    public static readonly TimeSpan Tolerancia = TimeSpan.FromMinutes(30);
    public const string Pendiente = "Pendiente";
    public const string Atendida = "Atendida";
    public const string NoSePresento = "No se presentó";

    /// <summary>Dos turnos de una hora se pisan si sus intervalos [inicio, inicio + 1 h) se cruzan.</summary>
    public static bool SeSolapan(DateTime inicioA, DateTime inicioB) =>
        inicioA < inicioB.Add(Duracion) && inicioB < inicioA.Add(Duracion);

    public static bool DebeMarcarNoSePresento(string estado, DateTime inicio, DateTime ahora) =>
        estado == Pendiente && ahora > inicio.Add(Tolerancia);

    /// <summary>Una reserva pendiente dentro de la tolerancia, o una atendida, ocupa su hora. «No se presentó» no ocupa.</summary>
    public static bool OcupaSector(string estado, DateTime inicio, DateTime ahora) =>
        estado == Atendida || (estado == Pendiente && !DebeMarcarNoSePresento(estado, inicio, ahora));

    public static void ValidarMarcaAtendida(string estado, DateTime inicio, DateTime ahora)
    {
        if (estado == Atendida) throw new ReglaNegocioException("La reserva ya estaba atendida.");
        if (estado == NoSePresento || DebeMarcarNoSePresento(estado, inicio, ahora))
            throw new ReglaNegocioException("Pasaron más de 30 minutos. La reserva ya no se puede marcar como atendida.");
        if (estado != Pendiente) throw new ReglaNegocioException("La reserva no se puede marcar como atendida.");
        if (ahora < inicio) throw new ReglaNegocioException("La reserva todavía no llegó a su horario.");
    }
}
