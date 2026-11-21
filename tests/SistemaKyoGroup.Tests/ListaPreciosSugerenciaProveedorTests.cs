using SistemaKyoGroup.Application.ListaPrecios;
using Xunit;

namespace SistemaKyoGroup.Tests;

public class ListaPreciosSugerenciaProveedorTests
{
    private static List<ProveedorRef> Proveedores(params ProveedorRef[] extra)
    {
        var l = new List<ProveedorRef>
        {
            new(1, "GRUPO DEMCA SRL", null, "Delico-Pernod"),
            new(2, "GASTRONOVO", null, null),
            new(3, "NACCATO (TORIKOS)", null, null),
            new(4, "JUALMAL DISTRIBUIDORA ARGENTINA", null, "JualMal"),
            new(5, "CASTRO HORACIO ALBERTO", null, null),
            new(7, "EL EMPORIO DE LANUS", null, null),
        };
        l.AddRange(extra);
        return l;
    }

    [Theory]
    [InlineData("DELICO ON GASTRO SELECCION #45 (2-11-2026).pdf")]
    [InlineData("DELICO ON VINOS & ESPUMANTES #45 (2-11-2026).pdf")]
    [InlineData("DELICO ON BEBIDAS & SPIRITS #45 (2-11-2026).pdf")]
    public void Sugiere_por_fantasia_cuando_el_nombre_del_proveedor_no_coincide(string archivo)
    {
        var r = ListaPreciosAnalizador.SugerirProveedores(archivo, Array.Empty<string>(), Proveedores());

        Assert.NotNull(r.Principal);
        Assert.Equal(1, r.Principal!.Id);
        Assert.True(r.Principal.Score >= 55, "debe alcanzar para autoseleccionarse");
        Assert.Contains("fantasía", r.Principal.Motivo);
        Assert.Equal(r.Principal.Id, r.Lista[0].Id);
    }

    [Theory]
    [InlineData("NACCATO.xlsx", 3)]
    [InlineData("JualMal.pdf", 4)]
    [InlineData("El emporio.xls", 7)]
    [InlineData("HORACIO CASTRO.xlsx", 5)]
    public void Sigue_priorizando_el_nombre_del_proveedor(string archivo, int idEsperado)
    {
        var r = ListaPreciosAnalizador.SugerirProveedores(archivo, Array.Empty<string>(), Proveedores());

        Assert.NotNull(r.Principal);
        Assert.Equal(idEsperado, r.Principal!.Id);
    }

    [Fact]
    public void Fantasia_exacta_gana_a_una_fantasia_parcial()
    {
        var provs = Proveedores(new ProveedorRef(6, "OTRO PROVEEDOR SA", null, "Delico"));

        var r = ListaPreciosAnalizador.SugerirProveedores("DELICO ON GASTRO SELECCION #45.pdf", Array.Empty<string>(), provs);

        Assert.Equal(6, r.Principal!.Id);
        Assert.Contains(r.Lista, s => s.Id == 1);
        Assert.Equal(r.Lista.Count, r.Lista.Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public void Palabras_genericas_no_generan_sugerencias_por_fantasia()
    {
        var provs = new List<ProveedorRef>
        {
            new(1, "ALPHA DISTRIBUIDORA SRL", null, "Distribuidora Norte"),
            new(2, "BETA DISTRIBUIDORA SA", null, null),
            new(3, "GAMMA DISTRIBUIDORA SA", null, null),
            new(4, "DELTA DISTRIBUIDORA SA", null, null),
        };

        var r = ListaPreciosAnalizador.SugerirProveedores("DISTRIBUIDORA.pdf", Array.Empty<string>(), provs);

        Assert.DoesNotContain(r.Lista, s => s.Motivo.Contains("fantasía") && s.Score >= 55);
    }

    [Fact]
    public void Sin_proveedores_no_sugiere_nada()
    {
        var r = ListaPreciosAnalizador.SugerirProveedores("DELICO.pdf", Array.Empty<string>(), new List<ProveedorRef>());

        Assert.Null(r.Principal);
        Assert.Empty(r.Lista);
    }
}
