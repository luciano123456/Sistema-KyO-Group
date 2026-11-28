using SistemaKyoGroup.Application.RecetasImport;

namespace SistemaKyoGroup.Tests;

public class RecetasImportPlantillaTests
{
    private static string? BuscarPlantilla()
    {
        var dir = new DirectoryInfo(Environment.GetEnvironmentVariable("KYO_REPO") ?? AppContext.BaseDirectory);
        while (dir != null)
        {
            var p = Path.Combine(dir.FullName, "Sistema KyoGroup.Application", "wwwroot", "plantillas", "Plantilla_Recetas_Subrecetas_KyO.xlsx");
            if (File.Exists(p)) return p;
            dir = dir.Parent;
        }
        return null;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void La_plantilla_descargable_se_lee_con_las_hojas_de_cada_pantalla(bool subrecetas)
    {
        var ruta = BuscarPlantilla();
        if (ruta == null) return; // la plantilla no está disponible desde donde corren los tests

        using var fs = File.OpenRead(ruta);
        var lec = RecetasImportLector.Leer(fs, "plantilla.xlsx", subrecetas);

        // La plantilla descargable viene vacía: tiene que encontrar las hojas y los encabezados,
        // y el único reclamo posible es que todavía no tiene filas cargadas.
        if (lec.Error != null)
        {
            Assert.Contains("no tiene filas cargadas", lec.Error);
            return;
        }
        Assert.NotEmpty(lec.Cabeceras);
        Assert.All(lec.Lineas, l => Assert.True(l.Tipo is "I" or "S"));
        Console.WriteLine($"{(subrecetas ? "SUB" : "REC")}: {lec.Cabeceras.Count} cabeceras, {lec.Lineas.Count} líneas, subs hoja: {lec.SkusSubrecetasHoja.Count}");
    }
}

