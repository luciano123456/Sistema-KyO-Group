using ClosedXML.Excel;
using SistemaKyoGroup.Application.RecetasImport;

namespace SistemaKyoGroup.Tests;

public class RecetasImportAnalizadorTests
{
    private record Cab(string Sku, string Nombre, string Cat, string Unidad, decimal Rinde);
    private record Lin(string Padre, string Tipo, string Sku, decimal Cantidad);

    // Libro con el mismo formato que la plantilla: encabezados en la fila 3, datos desde la 4.
    private static ImpLectura Leer(bool sub, Cab[] cabs, Lin[] lineas, string[]? skusSubsHoja = null)
    {
        using var wb = new XLWorkbook();
        var wsCab = wb.AddWorksheet(sub ? "SUBRECETAS" : "RECETAS");
        var wsComp = wb.AddWorksheet(sub ? "COMP_SUBRECETAS" : "COMP_RECETAS");
        var h = new[] { "SKU *", "Nombre *", "Categoría", "Unidad *", "Rinde *" };
        for (var i = 0; i < h.Length; i++) wsCab.Cell(3, i + 1).Value = h[i];
        for (var r = 0; r < cabs.Length; r++)
        {
            var c = cabs[r];
            wsCab.Cell(4 + r, 1).Value = c.Sku;
            wsCab.Cell(4 + r, 2).Value = c.Nombre;
            wsCab.Cell(4 + r, 3).Value = c.Cat;
            wsCab.Cell(4 + r, 4).Value = c.Unidad;
            wsCab.Cell(4 + r, 5).Value = c.Rinde;
        }

        var hc = new[] { sub ? "SKU subreceta *" : "SKU receta *", "Tipo componente *", "SKU componente *", "Cantidad *" };
        for (var i = 0; i < hc.Length; i++) wsComp.Cell(3, i + 1).Value = hc[i];
        for (var r = 0; r < lineas.Length; r++)
        {
            var l = lineas[r];
            wsComp.Cell(4 + r, 1).Value = l.Padre;
            wsComp.Cell(4 + r, 2).Value = l.Tipo;
            wsComp.Cell(4 + r, 3).Value = l.Sku;
            wsComp.Cell(4 + r, 4).Value = l.Cantidad;
        }

        if (!sub && skusSubsHoja != null)
        {
            var ws = wb.AddWorksheet("SUBRECETAS");
            for (var i = 0; i < h.Length; i++) ws.Cell(3, i + 1).Value = h[i];
            for (var r = 0; r < skusSubsHoja.Length; r++) ws.Cell(4 + r, 1).Value = skusSubsHoja[r];
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return RecetasImportLector.Leer(ms, "test.xlsx", sub);
    }

    private static ImpCatalogos Catalogos(List<ImpExistente>? subs = null, List<ImpExistente>? recetas = null) => new()
    {
        Unidades = new() { new ImpUnidad(1, "Unidad"), new ImpUnidad(2, "Kg"), new ImpUnidad(3, "Porción") },
        Insumos = new()
        {
            new ImpInsumo(1, "Harina", "100", "Kg", 10m),
            new ImpInsumo(2, "Azúcar", "200", "Kg", 20m),
            new ImpInsumo(3, "Sal sin precio", "300", "Kg", 0m),
        },
        Subrecetas = subs ?? new(),
        Recetas = recetas ?? new(),
        Categorias = new() { "Masas" },
    };

    private static ImpPlan Analizar(ImpLectura lec, ImpCatalogos cat, bool sub, bool actualizar = true)
    {
        Assert.Null(lec.Error);
        return RecetasImportAnalizador.Analizar(lec, cat, new ImpOpciones { EsSubrecetas = sub, ActualizarExistentes = actualizar });
    }

    private static VMImportacionFila Fila(ImpPlan p, string sku) => p.Preview.Filas.Single(f => f.Sku == sku);

    [Fact]
    public void Subreceta_que_lleva_otra_definida_mas_abajo_se_importa_y_va_despues_de_la_hija()
    {
        var lec = Leer(true,
            new[]
            {
                new Cab("S1", "Relleno", "Masas", "Kg", 2m),   // arriba de todo, lleva a S10 que todavía no se creó
                new Cab("S10", "Crema base", "Masas", "Kg", 1m),
            },
            new[]
            {
                new Lin("S1", "Subreceta", "S10", 3m),
                new Lin("S1", "Insumo", "200", 1m),
                new Lin("S10", "Insumo", "100", 2m),
            });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("alta", Fila(plan, "S1").Estado);
        Assert.Equal("alta", Fila(plan, "S10").Estado);
        Assert.Equal(new[] { "S10", "S1" }, plan.Unidades.Select(u => u.Key).ToArray());

        var s10 = plan.Unidades.Single(u => u.Key == "S10");
        Assert.Equal(20m, s10.CostoUnitario);

        var s1 = plan.Unidades.Single(u => u.Key == "S1");
        var lineaSub = s1.Lineas.Single(l => l.Tipo == 'S');
        Assert.Equal("S10", lineaSub.KeySub);
        Assert.Equal(60m, lineaSub.Subtotal);
        Assert.Equal(80m, s1.CostoPorcion);
        Assert.Equal(40m, s1.CostoUnitario);
        Assert.True(plan.Preview.PuedeConfirmar);
        Assert.Contains("S10 · Crema base", Fila(plan, "S1").UsaDeEstaTanda);
    }

    [Fact]
    public void Cadena_de_tres_niveles_en_orden_inverso_se_ordena_sola()
    {
        var lec = Leer(true,
            new[] { new Cab("A", "A", "", "Kg", 1m), new Cab("B", "B", "", "Kg", 1m), new Cab("C", "C", "", "Kg", 1m) },
            new[]
            {
                new Lin("A", "Subreceta", "B", 1m),
                new Lin("B", "Subreceta", "C", 1m),
                new Lin("C", "Insumo", "100", 1m),
            });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal(new[] { "C", "B", "A" }, plan.Unidades.Select(u => u.Key).ToArray());
        Assert.Equal(10m, plan.Unidades.Single(u => u.Key == "A").CostoUnitario);
        Assert.Contains("Sin categoría", plan.Unidades.Select(u => u.Categoria));
        Assert.Contains("Sin categoría", plan.Preview.CategoriasNuevas);
    }

    [Fact]
    public void Referencia_circular_se_marca_como_error_y_no_se_importa()
    {
        var lec = Leer(true,
            new[] { new Cab("A", "A", "", "Kg", 1m), new Cab("B", "B", "", "Kg", 1m), new Cab("OK", "Ok", "", "Kg", 1m) },
            new[]
            {
                new Lin("A", "Subreceta", "B", 1m),
                new Lin("B", "Subreceta", "A", 1m),
                new Lin("OK", "Insumo", "100", 1m),
            });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("error", Fila(plan, "A").Estado);
        Assert.Equal("error", Fila(plan, "B").Estado);
        Assert.Contains(Fila(plan, "A").Errores, e => e.Contains("circular"));
        Assert.Equal("alta", Fila(plan, "OK").Estado);
        Assert.Single(plan.Unidades);
    }

    [Fact]
    public void Subreceta_que_se_contiene_a_si_misma_es_error()
    {
        var lec = Leer(true, new[] { new Cab("A", "A", "", "Kg", 1m) },
            new[] { new Lin("A", "Subreceta", "A", 1m), new Lin("A", "Insumo", "100", 1m) });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("error", Fila(plan, "A").Estado);
        Assert.Empty(plan.Unidades);
    }

    [Fact]
    public void Ciclo_a_traves_de_una_subreceta_que_ya_esta_en_el_sistema_se_detecta()
    {
        // En el sistema: B (SKU "B") lleva a A (Id 1). El archivo dice que A lleva a B => A -> B -> A.
        var a = new ImpExistente(1, "A", "A", 2, "Kg", 1m, 10m, new List<ImpLineaExistente> { new('I', 1, 1m) });
        var b = new ImpExistente(2, "B", "B", 2, "Kg", 1m, 10m, new List<ImpLineaExistente> { new('S', 1, 1m) });
        var lec = Leer(true, new[] { new Cab("A", "A", "", "Kg", 1m) },
            new[] { new Lin("A", "Subreceta", "B", 1m) });

        var plan = Analizar(lec, Catalogos(new() { a, b }), true);

        Assert.Equal("error", Fila(plan, "A").Estado);
        Assert.Contains(Fila(plan, "A").Errores, e => e.Contains("circular"));
    }

    [Fact]
    public void Insumo_inexistente_da_error_y_la_que_depende_queda_bloqueada()
    {
        var lec = Leer(true,
            new[] { new Cab("PADRE", "Padre", "", "Kg", 1m), new Cab("HIJA", "Hija", "", "Kg", 1m) },
            new[]
            {
                new Lin("PADRE", "Subreceta", "HIJA", 1m),
                new Lin("PADRE", "Insumo", "100", 1m),
                new Lin("HIJA", "Insumo", "999", 1m),
            });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("error", Fila(plan, "HIJA").Estado);
        Assert.Equal("bloqueada", Fila(plan, "PADRE").Estado);
        Assert.Empty(plan.Unidades);
        Assert.False(plan.Preview.PuedeConfirmar);
    }

    [Fact]
    public void Subreceta_que_no_esta_en_la_hoja_ni_en_el_sistema_es_error()
    {
        var lec = Leer(true, new[] { new Cab("A", "A", "", "Kg", 1m) },
            new[] { new Lin("A", "Subreceta", "NOEXISTE", 1m) });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("error", Fila(plan, "A").Estado);
    }

    [Fact]
    public void Sku_repetido_en_la_hoja_es_error()
    {
        var lec = Leer(true,
            new[] { new Cab("A", "A", "", "Kg", 1m), new Cab("a", "A otra vez", "", "Kg", 1m) },
            new[] { new Lin("A", "Insumo", "100", 1m) });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Single(plan.Preview.Filas);
        Assert.Equal("error", plan.Preview.Filas[0].Estado);
        Assert.Contains(plan.Preview.Filas[0].Errores, e => e.Contains("repetido"));
    }

    [Fact]
    public void Unidad_inexistente_y_rinde_invalido_son_errores()
    {
        var lec = Leer(true,
            new[] { new Cab("A", "A", "", "Cajón", 1m), new Cab("B", "B", "", "Kg", 0m) },
            new[] { new Lin("A", "Insumo", "100", 1m), new Lin("B", "Insumo", "100", 1m) });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("error", Fila(plan, "A").Estado);
        Assert.Equal("error", Fila(plan, "B").Estado);
    }

    [Fact]
    public void Existente_con_los_mismos_datos_queda_sin_cambios_y_con_otros_actualiza()
    {
        var igual = new ImpExistente(5, "A", "A", 2, "Kg", 1m, 10m, new List<ImpLineaExistente> { new('I', 1, 1m) });
        var distinta = new ImpExistente(6, "B", "B", 2, "Kg", 1m, 10m, new List<ImpLineaExistente> { new('I', 1, 3m) });
        var lec = Leer(true,
            new[] { new Cab("A", "A", "", "Kg", 1m), new Cab("B", "B", "", "Kg", 1m) },
            new[] { new Lin("A", "Insumo", "100", 1m), new Lin("B", "Insumo", "100", 1m) });

        var plan = Analizar(lec, Catalogos(new() { igual, distinta }), true);

        Assert.Equal("sinCambios", Fila(plan, "A").Estado);
        Assert.Equal("actualizacion", Fila(plan, "B").Estado);
        Assert.Equal(6, plan.Unidades.Single().IdExistente);
    }

    [Fact]
    public void Sin_actualizar_existentes_se_omiten()
    {
        var existente = new ImpExistente(5, "A", "A", 2, "Kg", 1m, 10m, new List<ImpLineaExistente> { new('I', 1, 9m) });
        var lec = Leer(true, new[] { new Cab("A", "A", "", "Kg", 1m) }, new[] { new Lin("A", "Insumo", "100", 1m) });

        var plan = Analizar(lec, Catalogos(new() { existente }), true, actualizar: false);

        Assert.Equal("omitida", Fila(plan, "A").Estado);
        Assert.Empty(plan.Unidades);
    }

    [Fact]
    public void Subreceta_de_la_hoja_que_usa_otra_ya_cargada_toma_el_costo_del_sistema()
    {
        var hija = new ImpExistente(7, "H", "Hija", 2, "Kg", 1m, 15m, new List<ImpLineaExistente>());
        var lec = Leer(true, new[] { new Cab("P", "P", "", "Kg", 1m) },
            new[] { new Lin("P", "Subreceta", "H", 2m) });

        var plan = Analizar(lec, Catalogos(new() { hija }), true);

        var p = plan.Unidades.Single();
        Assert.Equal(7, p.Lineas.Single().IdDestino);
        Assert.Null(p.Lineas.Single().KeySub);
        Assert.Equal(30m, p.CostoPorcion);
    }

    [Fact]
    public void Cantidad_de_subreceta_dentro_de_subreceta_se_redondea_a_dos_decimales()
    {
        var hija = new ImpExistente(7, "H", "Hija", 2, "Kg", 1m, 10m, new List<ImpLineaExistente>());
        var lec = Leer(true, new[] { new Cab("P", "P", "", "Kg", 1m) },
            new[] { new Lin("P", "Subreceta", "H", 0.125m), new Lin("P", "Insumo", "100", 0.1234567m) });

        var plan = Analizar(lec, Catalogos(new() { hija }), true);

        var p = plan.Unidades.Single();
        Assert.Equal(0.13m, p.Lineas.Single(l => l.Tipo == 'S').Cantidad);
        Assert.Equal(0.123457m, p.Lineas.Single(l => l.Tipo == 'I').Cantidad);
    }

    [Fact]
    public void Ingrediente_repetido_se_suma()
    {
        var lec = Leer(true, new[] { new Cab("A", "A", "", "Kg", 1m) },
            new[] { new Lin("A", "Insumo", "100", 1m), new Lin("A", "Insumo", "100", 2m) });

        var plan = Analizar(lec, Catalogos(), true);

        var l = plan.Unidades.Single().Lineas.Single();
        Assert.Equal(3m, l.Cantidad);
        Assert.Equal(30m, l.Subtotal);
    }

    [Fact]
    public void Receta_usa_subreceta_del_sistema_y_costea()
    {
        var sub = new ImpExistente(7, "S1", "Salsa", 2, "Kg", 1m, 15m, new List<ImpLineaExistente>());
        var lec = Leer(false,
            new[] { new Cab("R1", "Pizza", "Pizzas", "Porción", 2m) },
            new[] { new Lin("R1", "Subreceta", "S1", 1m), new Lin("R1", "Insumo", "100", 1m) },
            new[] { "S1" });

        var plan = Analizar(lec, Catalogos(new() { sub }), false);

        var u = plan.Unidades.Single();
        Assert.Equal("alta", u.Estado);
        Assert.Equal(25m, u.CostoPorcion);
        Assert.Equal(12.5m, u.CostoUnitario);
        Assert.Contains("Pizzas", plan.Preview.CategoriasNuevas);
    }

    [Fact]
    public void Receta_con_subreceta_que_solo_esta_en_la_hoja_pide_importar_primero_las_subrecetas()
    {
        var lec = Leer(false,
            new[] { new Cab("R1", "Pizza", "Masas", "Porción", 1m) },
            new[] { new Lin("R1", "Subreceta", "S9", 1m) },
            new[] { "S9" });

        var plan = Analizar(lec, Catalogos(), false);

        var f = Fila(plan, "R1");
        Assert.Equal("error", f.Estado);
        Assert.Contains(f.Errores, e => e.Contains("importá primero las subrecetas"));
    }

    [Fact]
    public void Insumo_sin_precio_importa_con_advertencia()
    {
        var lec = Leer(true, new[] { new Cab("A", "A", "Masas", "Kg", 1m) }, new[] { new Lin("A", "Insumo", "300", 1m) });

        var plan = Analizar(lec, Catalogos(), true);

        Assert.Equal("alta", Fila(plan, "A").Estado);
        Assert.Contains(Fila(plan, "A").Advertencias, a => a.Contains("sin precio"));
        Assert.Equal(1, plan.Preview.SinPrecio);
    }

    [Fact]
    public void Libro_sin_las_hojas_de_la_plantilla_da_error_claro()
    {
        using var wb = new XLWorkbook();
        wb.AddWorksheet("Otra cosa").Cell(1, 1).Value = "x";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var lec = RecetasImportLector.Leer(ms, "x.xlsx", true);

        Assert.NotNull(lec.Error);
        Assert.Contains("SUBRECETAS", lec.Error);
    }
}
