using AutoBrillo.Web.Servicios;
namespace AutoBrillo.Web.Pages;
public partial class Lavados
{
    private List<VehiculoDto> vehiculos = []; private List<ProductoDto> productos = []; private List<PersonaDto> funcionarios = []; private List<LavadoSprintDto> lavados = []; private List<ReservaDto> reservasAtendidas = [];
    private List<FosaDto> fosas = [];
    private int vehiculo, idFosa, servicio, idEdicion, idReserva; private DateTime fecha = DateTime.Now; private HashSet<int> funcionariosSeleccionados = [], adicionalesSeleccionados = [];
    private bool puedeRegistrar, soloFuncionarios; private string filtroVehiculo = "";
    private IEnumerable<VehiculoDto> VehiculosVisibles => vehiculos.Where(v => (v.Activo && v.ClienteActivo) || v.Id_Vehiculos == vehiculo).Where(v => Coincide(filtroVehiculo, v.Patente, v.Cliente));
    protected override async Task CargarAsync()
    {
        puedeRegistrar = await Autenticacion.TieneAlgunRolAsync(RolesPantalla.Administrador, RolesPantalla.Caja);
        vehiculos = (await Operaciones.ObtenerAsync<List<VehiculoDto>>("api/vehiculos") ?? []).Where(x => x.Activo).ToList();
        productos = (await Gestion.ObtenerProductosAsync() ?? []).ToList();
        funcionarios = (await Gestion.ObtenerPersonasAsync() ?? []).Where(x => x.Activo && x.Tipos.Contains("Funcionario")).ToList();
        lavados = await Operaciones.ObtenerAsync<List<LavadoSprintDto>>("api/lavados") ?? [];
        fosas = await Operaciones.ObtenerAsync<List<FosaDto>>("api/fosas") ?? [];
        var agenda = await Operaciones.ObtenerAsync<AgendaDto>("api/reservas?estado=Atendida");
        reservasAtendidas = (agenda?.Reservas ?? []).Where(x => x.Id_Lavados is null || x.Id_Lavados == idEdicion).ToList();
    }
    private static bool Coincide(string filtro, params string?[] textos)
    {
        var texto = filtro.Trim();
        if (texto.Length == 0) return true;
        return textos.Any(t => t?.Contains(texto, StringComparison.OrdinalIgnoreCase) == true);
    }
    private static string TextoEstado(string estado, string? usuario, string? motivo)
    {
        if (string.IsNullOrWhiteSpace(usuario)) return estado;
        var detalle = string.IsNullOrWhiteSpace(motivo) ? "" : $": {motivo}";
        return $"{estado} por {usuario}{detalle}";
    }
    private void AlternarAdicional(int id) { if (soloFuncionarios) return; if (!adicionalesSeleccionados.Add(id)) adicionalesSeleccionados.Remove(id); }
    private void AlternarFuncionario(int id) { if (!funcionariosSeleccionados.Add(id)) funcionariosSeleccionados.Remove(id); }
    private async Task Registrar()
    {
        if (!puedeRegistrar && idEdicion == 0) { await Alertas.MostrarErrorGeneralAsync("Acceso denegado", "Solo Caja y Administrador pueden registrar lavados."); return; }
        if (vehiculo == 0 || servicio == 0 || funcionariosSeleccionados.Count == 0) { await Alertas.MostrarErrorGeneralAsync("Revisá los datos", "Seleccioná vehículo, servicio y uno o más funcionarios."); return; }
        if (idFosa == 0) { await Alertas.MostrarErrorGeneralAsync("Revisá los datos", "Seleccioná una fosa."); return; }
        var datos = new { id_Vehiculos = vehiculo, sector = 0, id_Fosas = idFosa, fecha, id_Servicios = new[] { servicio }, id_Adicionales = adicionalesSeleccionados.ToArray(), id_Participantes = funcionariosSeleccionados.ToArray(), id_Reservas = idReserva == 0 ? (int?)null : idReserva };
        var e = idEdicion == 0 ? await Operaciones.PostAsync("api/lavados", datos) : await Operaciones.PutAsync($"api/lavados/{idEdicion}", datos);
        if (await HuboErrorAsync("No se pudo guardar el lavado", e)) return;
        Limpiar();
        await CargarAsync();
    }
    private void Editar(LavadoSprintDto l) { idEdicion = l.Id_Lavados; vehiculo = l.Id_Vehiculos; idFosa = l.Id_Fosas; fecha = l.Fecha; idReserva = l.Id_Reservas ?? 0; servicio = l.Servicios.FirstOrDefault(x => !x.EsAdicional)?.Id_Productos ?? 0; adicionalesSeleccionados = l.Servicios.Where(x => x.EsAdicional).Select(x => x.Id_Productos).ToHashSet(); funcionariosSeleccionados = l.Participantes.Select(x => x.Id_Personas).ToHashSet(); soloFuncionarios = l.TieneVentaActiva; }
    private void Limpiar() { idEdicion = 0; vehiculo = 0; idFosa = 0; servicio = 0; idReserva = 0; fecha = DateTime.Now; funcionariosSeleccionados = []; adicionalesSeleccionados = []; soloFuncionarios = false; filtroVehiculo = ""; }
    private async Task Finalizar(LavadoSprintDto l)
    {
        var (error, resultado) = await Operaciones.PostLeerAsync<ResultadoLavado>($"api/lavados/{l.Id_Lavados}/finalizar", new { });
        if (await HuboErrorAsync("No se pudo terminar", error)) return;
        if (resultado?.Advertencias is { Count: > 0 })
            await Alertas.MostrarAvisoAsync("Lavado terminado con faltante de stock", string.Join(" ", resultado.Advertencias));
        await CargarAsync();
    }
    private async Task Cancelar(LavadoSprintDto l) { var motivo = await PedirMotivoAsync($"el lavado #{l.Id_Lavados}"); if (string.IsNullOrWhiteSpace(motivo)) return; if (await HuboErrorAsync("No se pudo cancelar", await Operaciones.PostAsync($"api/lavados/{l.Id_Lavados}/cancelar", new { motivo }))) return; await CargarAsync(); }
    private sealed class ResultadoLavado { public List<string> Advertencias { get; set; } = []; }
}
