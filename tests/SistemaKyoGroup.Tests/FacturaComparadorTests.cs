using SistemaKyoGroup.Application.ComprasFactura;
using SistemaKyoGroup.Application.ListaPrecios;

namespace SistemaKyoGroup.Tests;

public class FacturaComparadorTests
{
    [Theory]
    [InlineData("RC> Percep. Ing Brutos CABA - FACTURA")]
    [InlineData("RC> Percep. Ing Brutos CABA - FACTURA 6 120,67")]
    [InlineData("Percep. IVA 21% 450,00")]
    [InlineData("Percepción IIBB CABA")]
    [InlineData("Perc. Ing. Brutos")]
    [InlineData("IVA 21%")]
    [InlineData("Importe Total")]
    [InlineData("SUBTOTAL")]
    [InlineData("Redondeo 0,02")]
    [InlineData("Retención Ganancias")]
    [InlineData("Impuesto interno")]
    [InlineData("Neto gravado")]
    public void EsLineaNoProducto_DetectaFiscalesYTotales(string linea)
    {
        Assert.True(FacturaComparadorService.EsLineaNoProducto(linea));
    }

    [Theory]
    [InlineData("Mani Pelado")]
    [InlineData("Sesamo tostado negro")]
    [InlineData("Aceite girasol 5 lt")]
    [InlineData("Harina 0000")]
    [InlineData("BRICK DE SALMON AHUMADO")]
    [InlineData("DO HUEVOS FRESCOS BCOS.GDES.")]
    public void EsLineaNoProducto_NoRechazaInsumosReales(string linea)
    {
        Assert.False(FacturaComparadorService.EsLineaNoProducto(linea));
    }

    [Fact]
    public void ExtraerProductos_ExcluyePercepcionesEImpuestos()
    {
        var lectura = Lectura(
            "FACTURA A 0006-0097244",
            "Codigo Cantidad Descripcion Precio Importe",
            "Mani Pelado 1,015 16198,21",
            "Sesamo tostado negro 0,644 8960,85",
            "RC> Percep. Ing Brutos CABA - FACTURA 6 120,67",
            "Percep. IVA 21% 450,00",
            "TOTAL 25000");

        var prods = FacturaComparadorService.ExtraerProductosDeFactura(lectura);

        Assert.Equal(2, prods.Count);
        Assert.Contains(prods, p => p.Nombre.Contains("Mani", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(prods, p => p.Nombre.Contains("Sesamo", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => FacturaComparadorService.EsLineaNoProducto(p.Nombre));
    }

    [Fact]
    public void ExtraerProductos_LeeNombresCantidadesYPrecios_FacturaTipicaAfip()
    {
        // Texto limpio tipo factura AR (productos + percepción en el mismo documento)
        var lectura = Lectura(
            "AGRO COMERCIAL DEL CARMEN S.A.",
            "FACTURA A 0003-00210326",
            "Codigo Cantidad Descripcion P.Unitario P.Total",
            "374 2,350 KG BRICK DE SALMON AHUMADO 16500,00 38775,00",
            "901 29,640 KG SALMON FRESCO ENTERO 14100,00 417924,00",
            "Subtotal 456699,00",
            "Percep. II.BB. CABA 9133,98",
            "IVA Insc. 21,00 95906,79",
            "TOTAL 561739,77");

        var prods = FacturaComparadorService.ExtraerProductosDeFactura(lectura);

        Assert.Equal(2, prods.Count);

        var brick = Assert.Single(prods, p => p.Nombre.Contains("BRICK", StringComparison.OrdinalIgnoreCase)
                                              || p.Nombre.Contains("AHUMADO", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2.350m, brick.Cantidad);
        Assert.True(
            (brick.PrecioUnitario.HasValue && brick.PrecioUnitario.Value >= 1000m)
            || (brick.Importe.HasValue && brick.Importe.Value >= 1000m),
            $"Se esperaba precio/importe >= 1000; pu={brick.PrecioUnitario} imp={brick.Importe}");

        var salmon = Assert.Single(prods, p => p.Nombre.Contains("FRESCO", StringComparison.OrdinalIgnoreCase)
                                               || (p.Nombre.Contains("SALMON", StringComparison.OrdinalIgnoreCase)
                                                   && !p.Nombre.Contains("AHUMADO", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(29.640m, salmon.Cantidad);

        Assert.DoesNotContain(prods, p => p.Nombre.Contains("Percep", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => p.Nombre.Contains("IVA", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => p.Nombre.Contains("TOTAL", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ExtraerProductos_ResisteOcrSucioPeroRecuperaItems()
    {
        // Salida OCR realista (nombres pegados, unidades, sin precios limpios)
        var lectura = Lectura(
            "AGRO COMERCIAL DE",
            "Codigo Camidad Descrip",
            "nl 2,350 KG BRICKDE SALMONAHUMADO 7 ha",
            "29,640 KG SALMON FRESCO ENTERO",
            "Descuento % 0.00 Importe ; 0.00",
            "Son Pesos: Quinientos sesenta y un mil",
            "Subtotal Percep LB BB",
            "$ 456.699,00",
            "CABA",
            "CAE: B6473530407361");

        var prods = FacturaComparadorService.ExtraerProductosDeFactura(lectura);

        Assert.True(prods.Count >= 2, $"Se esperaban >=2 productos, hubo {prods.Count}: "
                                      + string.Join(" | ", prods.Select(p => p.Nombre)));
        Assert.Contains(prods, p => p.Cantidad == 2.350m);
        Assert.Contains(prods, p => p.Cantidad == 29.640m);
        Assert.Contains(prods, p => p.Nombre.Contains("SALMON", StringComparison.OrdinalIgnoreCase)
                                    || p.Nombre.Contains("BRICK", StringComparison.OrdinalIgnoreCase)
                                    || p.Nombre.Contains("AHUMADO", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => FacturaComparadorService.EsLineaNoProducto(p.Nombre));
    }

    [Fact]
    public void ExtraerProductos_OcrConWatermark_LeeHuevosYNoPercepcion()
    {
        // Texto típico tras preprocesado (producto + pie fiscal en el mismo doc)
        var lectura = Lectura(
            "Codigo Cantidad Doc/Kg Descripcion Precio Unitario Importe",
            "tr- 6.0 90 DO HUEVOS FRESCOS BCOS.GDES. 1763,09 158678,10",
            "sus-ToTa. ABASTO 158678,10",
            "RC-> Percep. Ing.Brutos CABA 3173,56",
            "IVA 21.00 % 33322,40",
            "TOTAL 195174,06",
            "AFIP observa: 00039 IMPORTANTE: El dia 6 de abril de 2025 se actualizo la version");

        var prods = FacturaComparadorService.ExtraerProductosDeFactura(lectura);

        Assert.Contains(prods, p => p.Nombre.Contains("HUEVOS", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => p.Nombre.Contains("Percep", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => p.Nombre.Contains("ABASTO", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(prods, p => p.Nombre.Contains("IMPORTANTE", StringComparison.OrdinalIgnoreCase));
        var huevos = Assert.Single(prods, p => p.Nombre.Contains("HUEVOS", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(6.0m, huevos.Cantidad);
        Assert.True(huevos.PrecioUnitario is >= 1000m || huevos.Importe is >= 1000m);
    }

    [Fact]
    public void ExtraerProductos_NoInventaProductosDesdeSoloPercepciones()
    {
        var lectura = Lectura(
            "RC> Percep. Ing Brutos CABA",
            "0006-0097244",
            "FACTURA",
            "SUB-TOTAL 158,678.10",
            "ABASTO",
            "IMPUESTOS RC 3,173.56",
            "I.V.A. 21.00 % | 33,322.40",
            "TOTAL | 195,174.06",
            "CAE :86473509919210");

        var prods = FacturaComparadorService.ExtraerProductosDeFactura(lectura);
        Assert.Empty(prods);
    }

    [Fact]
    public void Comparar_MatchPorNombresLeidos_ConCantidadYPrecio()
    {
        var lectura = Lectura(
            "Codigo Cantidad Descripcion Precio Importe",
            "1 6,000 DO HUEVOS FRESCOS BCOS.GDES. 1763,09 158678,10",
            "RC> Percep. Ing Brutos CABA 3173,56",
            "TOTAL 195174,06");

        var lineas = new List<FacturaLineaCompraDto>
        {
            new() { Indice = 0, IdInsumo = 10, Nombre = "Huevos frescos grandes", Sku = "HUE-01", CantRecibida = 5m, PrecioFactura = 1700m }
        };

        var r = FacturaComparadorService.Comparar(lectura, lineas);

        Assert.True(r.Ok);
        Assert.Single(r.ProductosFactura);
        Assert.Contains("HUEVOS", r.ProductosFactura[0].Nombre, StringComparison.OrdinalIgnoreCase);
        var match = Assert.Single(r.Matches, m => m.IndiceLinea == 0);
        Assert.True(match.Score >= FacturaComparadorService.MinScoreCoincidencia);
        Assert.Equal(6.000m, match.CantidadFactura);
        Assert.True(match.AplicarCantidad);
    }

    [Fact]
    public void Comparar_NoAsociaPercepcionConInsumosNiInventa100()
    {
        var lectura = Lectura(
            "FACTURA A 0006-0097244",
            "RC> Percep. Ing Brutos CABA - FACTURA 6 120,67",
            "Percep. IVA 450,00",
            "TOTAL 25000");

        var lineas = new List<FacturaLineaCompraDto>
        {
            new() { Indice = 0, IdInsumo = 1, Nombre = "Mani Pelado", Sku = "MP-01", CantRecibida = 1.015m, PrecioFactura = 16198.21m },
            new() { Indice = 1, IdInsumo = 2, Nombre = "Sesamo tostado negro", Sku = "STN-02", CantRecibida = 0.644m, PrecioFactura = 8960.85m }
        };

        var r = FacturaComparadorService.Comparar(lectura, lineas);

        Assert.False(r.Ok); // no quedó ningún producto válido
        Assert.Empty(r.ProductosFactura);
        Assert.DoesNotContain(r.Matches, m => m.Score >= 50 && m.IndiceLinea >= 0);
    }

    [Fact]
    public void Comparar_MatchRealPorTexto_SinUsarCodigoOcr()
    {
        var lectura = Lectura(
            "Codigo Cantidad Descripcion",
            "Mani Pelado 1,015 16198,21",
            "Sesamo tostado negro 0,644 8960,85",
            "RC> Percep. Ing Brutos CABA - FACTURA 6 120,67");

        var lineas = new List<FacturaLineaCompraDto>
        {
            new() { Indice = 0, IdInsumo = 1, Nombre = "Mani Pelado", Sku = "RC", CantRecibida = 1.015m, PrecioFactura = 16198.21m },
            new() { Indice = 1, IdInsumo = 2, Nombre = "Sesamo tostado negro", Sku = "RC", CantRecibida = 0.644m, PrecioFactura = 8960.85m }
        };

        var r = FacturaComparadorService.Comparar(lectura, lineas);

        Assert.True(r.Ok);
        Assert.Equal(2, r.ProductosFactura.Count);
        var matchesOk = r.Matches.Where(m => m.IndiceLinea >= 0).ToList();
        Assert.Equal(2, matchesOk.Count);
        Assert.Contains(matchesOk, m => m.NombreFactura.Contains("Mani", StringComparison.OrdinalIgnoreCase)
                                        && m.NombreSistema.Contains("Mani", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(matchesOk, m => m.NombreFactura.Contains("Sesamo", StringComparison.OrdinalIgnoreCase)
                                        && m.NombreSistema.Contains("Sesamo", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(r.Matches, m => m.NombreFactura.Contains("Percep", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DetectarZonaDetalle_CortaAntesDeTotales()
    {
        var lineas = new[]
        {
            "FACTURA A",
            "Codigo Cantidad Descripcion Precio",
            "1 2,00 ACEITE GIRASOL 1000",
            "2 1,00 HARINA 0000 500",
            "SUBTOTAL 1500",
            "Percep. IVA 100",
            "TOTAL 1600"
        };
        var (desde, hasta) = FacturaComparadorService.DetectarZonaDetalle(lineas);
        Assert.Equal(2, desde);
        Assert.Equal(3, hasta);
    }

    [Fact]
    public void TieneSolapamientoSemantico_FalseSiNoHayRelacion()
    {
        Assert.False(FacturaComparadorService.TieneSolapamientoSemantico(
            "RC> Percep. Ing Brutos CABA - FACTURA", "Mani Pelado"));
        Assert.True(FacturaComparadorService.TieneSolapamientoSemantico(
            "Mani Pelado x 1kg", "Mani Pelado"));
    }

    [Fact]
    public void Indice_CodigoPropioNoDebeUsarseComoPruebaDeTexto()
    {
        // Documenta el bug histórico: Buscar(ventana, linea.Sku) contra índice de compra
        // devolvía 100% por "el código coincide" aunque el texto fuera una percepción.
        var docs = new[]
        {
            new DocProducto { Id = 0, Codigo = "MP-01", Texto = "Mani Pelado" },
            new DocProducto { Id = 1, Codigo = "STN-02", Texto = "Sesamo tostado negro" }
        };
        var idx = new IndiceProductos(docs);

        var porCodigo = idx.Buscar("RC> Percep. Ing Brutos CABA - FACTURA", "MP-01", 3, 40);
        Assert.Contains(porCodigo, c => c.Score == 100 && c.Motivo.Contains("código", StringComparison.OrdinalIgnoreCase));

        // El comparador de factura NO debe pasar código: sin overlap → sin candidato útil
        var soloTexto = idx.Buscar("RC> Percep. Ing Brutos CABA - FACTURA", null, 3, 40);
        Assert.Empty(soloTexto);
    }

    [Fact]
    public void ElegirMejorTexto_PrefiereElConMasSenalesDeItems()
    {
        var malo = "FACTURA\nTOTAL 100\nCAE 123";
        var bueno = "Codigo Cantidad Descripcion\n2,350 KG SALMON FRESCO ENTERO 14100\nSubtotal 100";
        var elegido = FacturaTextoExtractor.ElegirMejorTexto(malo, bueno);
        Assert.Contains("SALMON", elegido, StringComparison.OrdinalIgnoreCase);
    }

    private static FacturaTextoResultado Lectura(params string[] lineas) => new()
    {
        Ok = true,
        Origen = "ocr",
        Texto = string.Join("\n", lineas),
        Lineas = lineas.ToList()
    };
}
