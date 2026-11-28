using SistemaKyoGroup.Application.ListaPrecios;

namespace SistemaKyoGroup.Tests;

/// <summary>
/// Casos inspirados en listas reales de proveedores (ADL, verdulería, carnes, mayorista PDF, etc.).
/// </summary>
public class ListaPreciosFormatosRealesTests
{
    private static List<TablaDetectada> Detectar(HojaCruda hoja)
    {
        var avisos = new List<string>();
        return ListaPreciosDetector.Detectar(new[] { hoja }, avisos);
    }

    [Fact]
    public void Verduleria_UnKgYBulto_PrefiereUnitario()
    {
        var hoja = new HojaCruda { Nombre = "lista 1611" };
        hoja.Filas.Add(new object?[] { "PRODUCTO", "$ UN/KG", "$ BULTO", "PRODUCTO", "$ UN/KG", "$ BULTO" });
        hoja.Filas.Add(new object?[] { "ACELGA", 1200.0, 18000.0, "NARANJA", 1400.0, 15000.0 });
        hoja.Filas.Add(new object?[] { "AJO", 1200.0, null, "PAPA LAVADA", 2200.0, 38000.0 });
        hoja.Filas.Add(new object?[] { "ANANA", 5000.0, null, "PEREJIL", 3500.0, null });

        var tablas = Detectar(hoja);
        // Bloques lado a lado con la misma firma se consolidan en una sola tabla (como Horacio Castro).
        Assert.NotEmpty(tablas);
        Assert.Contains(tablas, t => t.Roles.Contains(RolColumna.PrecioUnitario));
        Assert.Contains(tablas, t => t.Roles.Contains(RolColumna.Precio));
        Assert.Contains(tablas, t => t.Roles.Contains(RolColumna.Descripcion));
        Assert.True(tablas.Sum(t => t.Filas.Count) >= 6);
    }

    [Fact]
    public void FrutosPao_MultiPrecioBolsaCajonKg_ConservaAlternativas()
    {
        var hoja = new HojaCruda { Nombre = "FRUTOSPAO" };
        // Izq A–E con BOLSA; der F–I sin BOLSA (mismo patrón horizontal).
        hoja.Filas.Add(new object?[] { "PRODUCTO", "BOLSA", "CAJÓN", "KG", "PAQ.", "PRODUCTO", "CAJÓN", "KG", "PAQ." });
        hoja.Filas.Add(new object?[] { "acelga", null, 12900.0, 1200.0, 1250.0, "uva verde chile", 92000.0, 10000.0, null });
        hoja.Filas.Add(new object?[] { "ajo grande caja de 5kg", 42000.0, null, null, 900.0, "banana ecuador", 39900.0, 2200.0, null });
        hoja.Filas.Add(new object?[] { "albahaca", null, 15900.0, 6500.0, 800.0, "arándanos", 22000.0, null, 2200.0 });

        var tablas = Detectar(hoja);
        // Bloques asimétricos se consolidan en una sola lista importable.
        var t = Assert.Single(tablas);
        Assert.Contains(RolColumna.Descripcion, t.Roles);
        Assert.Contains(RolColumna.PrecioUnitario, t.Roles); // KG
        Assert.True(t.Roles.Count(r => r == RolColumna.Precio) >= 2, "BOLSA/CAJÓN/PAQ deben quedar como precio (primer positivo)");
        Assert.True(t.RequiereRevision, "Varias columnas de precio → pedir confirmación");
        Assert.NotEmpty(t.Dudas);
        Assert.True(t.Filas.Count >= 6, "Izquierda + derecha");

        var iDesc = t.Roles.IndexOf(RolColumna.Descripcion);
        var descs = t.Filas.Select(f => f[iDesc]?.ToString() ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("acelga", descs);
        Assert.Contains("uva verde chile", descs); // solo existe en el bloque derecho
        Assert.Contains("banana ecuador", descs);
    }

    [Fact]
    public void CortesVacunos_DosColumnasLadoALado()
    {
        var hoja = new HojaCruda { Nombre = "Cortes", EsPdf = true };
        hoja.Filas.Add(new object?[] { "Cortes vacunos", "Precio por kilo", "Cortes de Pollo", "Precio por kilo" });
        hoja.Filas.Add(new object?[] { "Lomo con cordon", 26000.0, "Cajon de pollos", 8900.0 });
        hoja.Filas.Add(new object?[] { "Peceto", 20000.0, "Alitas", 3900.0 });
        hoja.Filas.Add(new object?[] { "Bife de chorizo", 21000.0, "Pata y muslo", 5200.0 });
        hoja.Filas.Add(new object?[] { "Cuadril", 17800.0, "Morcilla Atada", 5900.0 });

        var tablas = Detectar(hoja);
        // Misma estructura lado a lado → se consolidan (como Horacio Castro).
        Assert.NotEmpty(tablas);
        Assert.True(tablas.Sum(t => t.Filas.Count) >= 8, "Debe traer vacunos + pollo");
        Assert.Contains(tablas, t =>
            t.Roles.Contains(RolColumna.Descripcion) &&
            (t.Roles.Contains(RolColumna.Precio) || t.Roles.Contains(RolColumna.PrecioUnitario)));
        var descs = tablas.SelectMany(t =>
        {
            var i = t.Roles.IndexOf(RolColumna.Descripcion);
            return t.Filas.Select(f => f[i]?.ToString() ?? "");
        }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("Lomo con cordon", descs);
        Assert.Contains("Alitas", descs);
    }

    [Fact]
    public void SushiClub_CodigoSinEncabezado()
    {
        var hoja = new HojaCruda { Nombre = "SUSHICLUB" };
        hoja.Filas.Add(new object?[] { null, "PRODUCTOS SUSHICLUB", "PRECIO SIN IVA" });
        hoja.Filas.Add(new object?[] { "ARR.C.SUS", "ARROLLADOS PRIM. CARNE (CAJA X 36)", 33318.0 });
        hoja.Filas.Add(new object?[] { "ARR.V.SU", "ARROLLADOS PRIM. VEGETALES (CAJA X 36)", 32665.0 });
        hoja.Filas.Add(new object?[] { "GYO.CER.24", "GYOSAS CERDO (CAJA X 24)", 22916.0 });
        hoja.Filas.Add(new object?[] { "SO.CBZ", "SORRENTINOS DE CALABAZA", 10470.0 });

        var t = Assert.Single(Detectar(hoja));
        Assert.Contains(RolColumna.Codigo, t.Roles);
        Assert.Contains(RolColumna.Descripcion, t.Roles);
        Assert.Contains(RolColumna.Precio, t.Roles);
        Assert.Equal(4, t.Filas.Count);
        var iCod = t.Roles.IndexOf(RolColumna.Codigo);
        Assert.Equal("ARR.C.SUS", t.Filas[0][iCod]?.ToString());
    }

    [Fact]
    public void MayoristaPdf_EncabezadoMultilinea_UsaPrecioBase()
    {
        var hoja = new HojaCruda { Nombre = "MAYORISTA", EsPdf = true };
        hoja.Filas.Add(new object?[] { "LISTA DE PRECIOS OCTUBRE 2026" });
        hoja.Filas.Add(new object?[] { "COD", null, "U. DE", "PRECIO", "IVA", "PRECIO" });
        hoja.Filas.Add(new object?[] { null, "DESCRIP", null, null, null, null });
        hoja.Filas.Add(new object?[] { "ARTIC", null, "MEDIDA", "BASE", null, "FINAL" });
        hoja.Filas.Add(new object?[] { "010004", "ACEITE DE SESAMO PICANTE 33 ML", "C01", 5371.91, 1128.1, 6500.01 });
        hoja.Filas.Add(new object?[] { "010005", "ACEITE DE SESAMO TOSTADO 100 ML", "C01", 4545.46, 954.55, 5500.01 });
        hoja.Filas.Add(new object?[] { "010006", "ACEITE DE SESAMO TOSTADO 500 ML", "C01", 14876.03, 3123.97, 18000.0 });

        var t = Assert.Single(Detectar(hoja));
        Assert.False(t.Inferida);
        Assert.Contains(RolColumna.Codigo, t.Roles);
        Assert.Contains(RolColumna.Descripcion, t.Roles);
        Assert.Contains(RolColumna.Precio, t.Roles);
        var iPre = t.Roles.IndexOf(RolColumna.Precio);
        Assert.Equal(5371.91, Assert.IsType<double>(t.Filas[0][iPre]));
        var headerPrecio = TextoProducto.Limpiar(t.Encabezados[iPre]);
        Assert.DoesNotContain("iva", headerPrecio.Replace("sin iva", ""));
        Assert.Contains("base", headerPrecio);
    }

    [Fact]
    public void Adl_DescuentoFijoEnEncabezado()
    {
        var hoja = new HojaCruda { Nombre = "ADL" };
        hoja.Filas.Add(new object?[] { "CODIGO", "ALCOHOLES", "Precio S/IVA", "Descuento 10%" });
        hoja.Filas.Add(new object?[] { "3001", "DISH WASH x 5 Lts", 12338.77, 11104.89 });
        hoja.Filas.Add(new object?[] { "3083", "LOMIR ALCOHOL 70 % x 5 Lts", 16033.05, 14429.75 });
        hoja.Filas.Add(new object?[] { "3003", "SANICOL Alcohol Fino x 500 cc", 2699.10, 2429.19 });

        var t = Assert.Single(Detectar(hoja));
        Assert.Equal(10m, t.DescuentoFijo);
        Assert.Contains(RolColumna.Codigo, t.Roles);
        Assert.Contains(RolColumna.Precio, t.Roles);
        Assert.Equal(3, t.Filas.Count);
        // Encabezados típicos → no debería molestar pidiendo revisión.
        Assert.False(t.RequiereRevision);
    }

    [Fact]
    public void EncabezadosDebiles_PideConfirmacionDeMapeo()
    {
        var hoja = new HojaCruda { Nombre = "rara" };
        hoja.Filas.Add(new object?[] { "Cosas", "Bolsa", "Cajón" });
        hoja.Filas.Add(new object?[] { "acelga", 1000.0, 12000.0 });
        hoja.Filas.Add(new object?[] { "ajo", 2000.0, 15000.0 });
        hoja.Filas.Add(new object?[] { "papa", 800.0, 18000.0 });

        var t = Assert.Single(Detectar(hoja));
        Assert.True(t.RequiereRevision);
        Assert.NotEmpty(t.Dudas);
        Assert.Contains(t.RolesDudosos, d => d);
    }

    [Fact]
    public void HoracioCastro_DobleColumnaConCodigo()
    {
        var hoja = new HojaCruda { Nombre = "HORACIO" };
        hoja.Filas.Add(new object?[] { "Codigo", "Descripcion", "Precio", null, null, "Codigo", "Descripcion", "Precio" });
        hoja.Filas.Add(new object?[] { "38300", "Film de PVC 38c", 17080.0, null, null, "BB5", "Bandeja aluminio B5", 199.0 });
        hoja.Filas.Add(new object?[] { "PY45", "Film de PVC 45c", 27849.0, null, null, "BR3", "Bandeja aluminio R3", 144.0 });
        hoja.Filas.Add(new object?[] { "1004", "Bobinas limpieza", 27055.0, null, null, "TR3", "Tapa bandeja R3", 95.0 });

        var tablas = Detectar(hoja);
        Assert.NotEmpty(tablas);
        Assert.True(tablas.Sum(t => t.Filas.Count) >= 6);
        Assert.All(tablas, t =>
        {
            Assert.Contains(RolColumna.Codigo, t.Roles);
            Assert.Contains(RolColumna.Descripcion, t.Roles);
            Assert.Contains(RolColumna.Precio, t.Roles);
        });
    }
}
