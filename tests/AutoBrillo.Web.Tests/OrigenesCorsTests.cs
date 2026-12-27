using AutoBrillo.Api.Seguridad;
using Xunit;

namespace AutoBrillo.Web.Tests;

public class OrigenesCorsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" , ; ")]
    public void Valor_vacio_no_devuelve_origenes(string? valor)
    {
        Assert.Empty(OrigenesCors.Parsear(valor));
    }

    [Fact]
    public void Un_solo_origen_se_conserva()
    {
        Assert.Equal(["https://autobrillo-lemon.vercel.app"], OrigenesCors.Parsear("https://autobrillo-lemon.vercel.app"));
    }

    [Fact]
    public void Un_solo_origen_con_espacios_se_recorta()
    {
        Assert.Equal(["http://localhost:5003"], OrigenesCors.Parsear("  http://localhost:5003  "));
    }

    [Fact]
    public void Varios_origenes_separados_por_coma()
    {
        var origenes = OrigenesCors.Parsear("https://autobrillo.tech, https://www.autobrillo.tech, https://autobrillo-lemon.vercel.app");

        Assert.Equal(
        [
            "https://autobrillo.tech",
            "https://www.autobrillo.tech",
            "https://autobrillo-lemon.vercel.app"
        ], origenes);
    }

    [Fact]
    public void Varios_origenes_separados_por_punto_y_coma()
    {
        var origenes = OrigenesCors.Parsear("https://autobrillo.tech;https://www.autobrillo.tech");

        Assert.Equal(["https://autobrillo.tech", "https://www.autobrillo.tech"], origenes);
    }

    [Fact]
    public void Descarta_entradas_vacias_y_acepta_separadores_mezclados()
    {
        var origenes = OrigenesCors.Parsear(" , https://autobrillo.tech ;; https://www.autobrillo.tech, ");

        Assert.Equal(["https://autobrillo.tech", "https://www.autobrillo.tech"], origenes);
    }
}
