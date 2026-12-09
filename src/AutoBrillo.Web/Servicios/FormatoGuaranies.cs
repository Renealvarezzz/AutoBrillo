using System.Globalization;

namespace AutoBrillo.Web.Servicios;

/// <summary>Guaraníes enteros con punto de miles (5.298.000) y un solo formato de porcentaje.</summary>
public static class FormatoGuaranies
{
    private static readonly CultureInfo Cultura = Crear();

    public static string Gs(decimal valor) => decimal.Truncate(valor).ToString("#,0", Cultura);

    public static string Porcentaje(decimal valor)
    {
        var texto = valor == decimal.Truncate(valor)
            ? valor.ToString("0", Cultura)
            : valor.ToString("0.##", Cultura);
        return texto + " %";
    }

    private static CultureInfo Crear()
    {
        var cultura = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        cultura.NumberFormat.NumberGroupSeparator = ".";
        cultura.NumberFormat.NumberDecimalSeparator = ",";
        return cultura;
    }
}
