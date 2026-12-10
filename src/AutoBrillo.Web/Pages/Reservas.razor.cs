using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Agenda por fecha y sector. La hora de referencia sale del servidor.</summary>
public partial class Reservas
{
    private List<PersonaDto> clientes = [];
    private List<VehiculoDto> vehiculos = [];
    private List<ReservaDto> reservas = [];
    private List<FosaDto> fosas = [];
    private int idCliente, idVehiculo, idFosa, idEdicion;
    private DateTime inicio;
    private DateTime dia;
    private bool horarioListo;
    private string filtroCliente = "";
    private string filtroVehiculo = "";

    private IEnumerable<PersonaDto> ClientesVisibles => clientes.Where(x => Coincide(filtroCliente, x.Nombre));
    private IEnumerable<VehiculoDto> vehiculosDelCliente => vehiculos.Where(x => x.Id_Personas == idCliente && x.Activo && x.ClienteActivo);
    private IEnumerable<VehiculoDto> VehiculosVisibles => vehiculosDelCliente.Where(x => Coincide(filtroVehiculo, x.Patente));

    private static bool Coincide(string filtro, params string?[] textos)
    {
        var texto = filtro.Trim();
        if (texto.Length == 0) return true;
        return textos.Any(t => t?.Contains(texto, StringComparison.OrdinalIgnoreCase) == true);
    }

    protected override async Task CargarAsync()
    {
        clientes = (await Gestion.ObtenerPersonasAsync() ?? []).Where(x => x.Activo && x.Tipos.Contains("Cliente")).ToList();
        vehiculos = (await Operaciones.ObtenerAsync<List<VehiculoDto>>("api/vehiculos") ?? []).Where(x => x.Activo && x.ClienteActivo).ToList();
        fosas = await Operaciones.ObtenerAsync<List<FosaDto>>("api/fosas") ?? [];
        await CargarAgendaAsync(null);
    }

    private void AlCambiarCliente()
    {
        if (vehiculosDelCliente.All(x => x.Id_Vehiculos != idVehiculo)) idVehiculo = 0;
    }

    private async Task Filtrar() => await CargarAgendaAsync(dia);

    private async Task CargarAgendaAsync(DateTime? fecha)
    {
        var url = fecha is null ? "api/reservas" : $"api/reservas?fecha={fecha:yyyy-MM-dd}";
        var agenda = await Operaciones.ObtenerAsync<AgendaDto>(url);
        if (agenda is null) return;
        reservas = agenda.Reservas;
        if (!horarioListo)
        {
            inicio = agenda.Ahora;
            dia = agenda.Ahora.Date;
            horarioListo = true;
        }
    }

    private async Task Guardar()
    {
        if (idCliente == 0 || idVehiculo == 0)
        {
            await Alertas.MostrarErrorGeneralAsync("Revisá los datos", "Seleccioná el cliente y un vehículo registrado.");
            return;
        }

        if (idFosa == 0) { await Alertas.MostrarErrorGeneralAsync("Revisá los datos", "Seleccioná una fosa."); return; }
        var datos = new { id_Personas = idCliente, id_Vehiculos = idVehiculo, sector = 0, id_Fosas = idFosa, fecha = inicio };
        var error = idEdicion == 0
            ? await Operaciones.PostAsync("api/reservas", datos)
            : await Operaciones.PutAsync($"api/reservas/{idEdicion}", datos);
        if (await HuboErrorAsync("No se pudo guardar la reserva", error)) return;
        CancelarEdicion();
        await CargarAgendaAsync(dia);
    }

    private void Editar(ReservaDto reserva)
    {
        idEdicion = reserva.Id_Reservas;
        idCliente = reserva.Id_Personas;
        idVehiculo = reserva.Id_Vehiculos;
        idFosa = reserva.Id_Fosas;
        inicio = reserva.Fecha;
        dia = reserva.Fecha.Date;
    }

    private void CancelarEdicion()
    {
        idEdicion = 0;
        idCliente = 0;
        idVehiculo = 0;
        idFosa = 0;
    }

    private async Task Atender(ReservaDto reserva)
    {
        if (await HuboErrorAsync("No se pudo marcar la reserva", await Operaciones.PostAsync($"api/reservas/{reserva.Id_Reservas}/atender", new { }))) return;
        await CargarAgendaAsync(dia);
    }
}
