using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.Application.ListaPrecios;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Tests;

public class ListaPreciosPresentacionTests
{
    [Theory]
    [InlineData("Presentación")]
    [InlineData("Presentacion")]
    [InlineData("Envase")]
    [InlineData("Formato")]
    [InlineData("Packing")]
    [InlineData("Unidad de medida")]
    [InlineData("Capacidad")]
    public void Detector_AsignaRolPresentacion_AEncabezadosTipicos(string encabezado)
    {
        var hoja = new HojaCruda { Nombre = "Lista" };
        hoja.Filas.Add(new object?[] { "Código", "Producto", encabezado, "Precio" });
        hoja.Filas.Add(new object?[] { "A1", "Aceite girasol", "x 5 lt", 1200.0 });
        hoja.Filas.Add(new object?[] { "A2", "Vinagre", "750 ml", 800.0 });

        var avisos = new List<string>();
        var tablas = ListaPreciosDetector.Detectar(new[] { hoja }, avisos);

        Assert.NotEmpty(tablas);
        Assert.Contains(RolColumna.Presentacion, tablas[0].Roles);
        Assert.Contains(RolColumna.Descripcion, tablas[0].Roles);
        Assert.Contains(RolColumna.Precio, tablas[0].Roles);
    }

    [Fact]
    public void Combinar_NoDuplicaSiLaPresentacionYaEstaEnLaDescripcion()
    {
        Assert.Equal("Aceite 5 lt", TextoProducto.Combinar("Aceite 5 lt", "5 lt"));
        Assert.Equal("Aceite 5 lt", TextoProducto.Combinar("Aceite", "5 lt"));
        Assert.Equal("5 lt", TextoProducto.Combinar("", "5 lt"));
    }

    [Fact]
    public void ComponerParaGuardar_PriorizaConservarPresentacionAlRecortar()
    {
        var nombreLargo = new string('A', 140);
        var guardado = TextoProducto.ComponerParaGuardar(nombreLargo, "x 5 lt", 150);

        Assert.True(guardado.Length <= 150);
        Assert.EndsWith("x 5 lt", guardado);
        Assert.Contains("A", guardado);
    }

    [Fact]
    public void Indice_PrefiereElInsumoConLaMismaPresentacion()
    {
        var docs = new[]
        {
            new DocProducto { Id = 1, Texto = TextoProducto.Combinar("Aceite girasol", "900 cc"), Origen = "catalogo" },
            new DocProducto { Id = 2, Texto = TextoProducto.Combinar("Aceite girasol", "5 lt"), Origen = "catalogo" },
        };
        var idx = new IndiceProductos(docs);

        var r = idx.Buscar(TextoProducto.Combinar("Aceite girasol", "5 litros"), null, 2, 30);

        Assert.NotEmpty(r);
        Assert.Equal(2, r[0].Id);
        if (r.Count > 1)
            Assert.True(r[0].Score >= r[1].Score);
    }

    [Fact]
    public async Task SugerirVinculos_UsaPresentacionDelCatalogoParaMejorMatch()
    {
        await using var db = new SistemaKyoGroupContext(new DbContextOptionsBuilder<SistemaKyoGroupContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        db.Proveedores.Add(new Proveedor { Id = 1, Nombre = "Proveedor Test" });
        db.Insumos.AddRange(
            new Insumo { Id = 10, Sku = "AG-900", Descripcion = "Aceite girasol", Activo = true },
            new Insumo { Id = 11, Sku = "AG-5L", Descripcion = "Aceite girasol", Activo = true });
        db.Set<InsumoFicha>().AddRange(
            new InsumoFicha { IdInsumo = 10, Presentacion = "900 cc" },
            new InsumoFicha { IdInsumo = 11, Presentacion = "5 lt" });
        // Descripción de lista ya trae la presentación (como al importar).
        db.ProveedoresInsumosListas.Add(new ProveedoresInsumosLista
        {
            Id = 200,
            IdProveedor = 1,
            Descripcion = "Aceite girasol 5 lt",
            CostoUnitario = 15
        });
        await db.SaveChangesAsync();

        var res = await new ListaPreciosImportService(db).SugerirVinculos(1, 40, 50);
        var item = Assert.Single(res.Items);
        Assert.Equal(11, item.Candidatos[0].IdInsumo);
        Assert.Equal("5 lt", item.Candidatos[0].Presentacion);
    }
}
