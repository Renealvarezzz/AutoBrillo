using AutoBrillo.Web.Servicios;

namespace AutoBrillo.Web.Pages;

/// <summary>Alta, nombre y activación de fosas. Solo el Administrador.</summary>
public partial class Fosas
{
    private List<FosaDto> fosas = [];
    private int idEdicion;
    private int numero = 11;
    private string nombre = "";

    protected override async Task CargarAsync()
    {
        fosas = await Operaciones.ObtenerAsync<List<FosaDto>>("api/fosas") ?? [];
        if (idEdicion == 0)
            numero = fosas.Count == 0 ? 1 : fosas.Max(f => f.Numero) + 1;
    }

    private async Task Guardar()
    {
        if (idEdicion == 0)
        {
            if (numero <= 0 || string.IsNullOrWhiteSpace(nombre))
            {
                await Alertas.MostrarErrorGeneralAsync("Revisá los datos", "Indicá un número y el nombre de la fosa.");
                return;
            }

            if (await HuboErrorAsync("No se pudo agregar la fosa", await Operaciones.PostAsync("api/fosas", new { numero, nombre }))) return;
        }
        else if (await HuboErrorAsync("No se pudo guardar la fosa", await Operaciones.PutAsync($"api/fosas/{idEdicion}", new { nombre, activa = fosas.First(f => f.Id_Fosas == idEdicion).Activa })))
        {
            return;
        }

        Cancelar();
        await CargarAsync();
    }

    private async Task CambiarEstado(FosaDto fosa)
    {
        if (await HuboErrorAsync("No se pudo cambiar la fosa", await Operaciones.PutAsync($"api/fosas/{fosa.Id_Fosas}", new { nombre = fosa.Nombre, activa = !fosa.Activa }))) return;
        await CargarAsync();
    }

    private void Editar(FosaDto fosa)
    {
        idEdicion = fosa.Id_Fosas;
        numero = fosa.Numero;
        nombre = fosa.Nombre;
    }

    private void Cancelar()
    {
        idEdicion = 0;
        nombre = "";
    }
}
