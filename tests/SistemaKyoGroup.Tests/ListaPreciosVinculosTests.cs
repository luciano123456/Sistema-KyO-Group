using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Application.ListaPrecios;

namespace SistemaKyoGroup.Tests;

public class ListaPreciosVinculosTests
{
    [Theory]
    [InlineData(new[] { 90, 88 }, true)]
    [InlineData(new[] { 90, 85 }, true)]
    [InlineData(new[] { 90, 80 }, false)]
    [InlineData(new[] { 100, 99 }, false)]   // el código coincide: no hay duda
    [InlineData(new[] { 90 }, false)]
    [InlineData(new int[0], false)]
    public void EsAmbigua_DependeDeLaDistanciaEntreLosDosMejores(int[] scores, bool esperado)
        => Assert.Equal(esperado, ListaPreciosImportService.EsAmbigua(scores));

    [Fact]
    public async Task AvisaSiElProveedorYaTieneOtroItemVinculadoAlMismoInsumo()
    {
        await using var db = new SistemaKyoGroupContext(new DbContextOptionsBuilder<SistemaKyoGroupContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        db.Proveedores.AddRange(
            new Proveedor { Id = 1, Nombre = "Proveedor Uno" },
            new Proveedor { Id = 2, Nombre = "Proveedor Dos" });
        db.Insumos.Add(new Insumo { Id = 10, Sku = "A-1", Descripcion = "Aceite de girasol 900 cc", Activo = true });
        db.ProveedoresInsumosListas.AddRange(
            new ProveedoresInsumosLista { Id = 100, IdProveedor = 1, Descripcion = "Aceite girasol 900cc caja", CostoUnitario = 10 },   // ya vinculado
            new ProveedoresInsumosLista { Id = 101, IdProveedor = 1, Descripcion = "Aceite de girasol 900 cc", CostoUnitario = 11 },    // pendiente, mismo proveedor
            new ProveedoresInsumosLista { Id = 102, IdProveedor = 2, Descripcion = "Aceite de girasol 900 cc", CostoUnitario = 12 });   // pendiente, otro proveedor
        db.InsumosProveedores.Add(new InsumosProveedor { Id = 1, IdInsumo = 10, IdProveedor = 1, IdListaProveedor = 100 });
        await db.SaveChangesAsync();

        var res = await new ListaPreciosImportService(db).SugerirVinculos(0, 40, 100);

        var mismoProv = res.Items.Single(i => i.IdLista == 101);
        var otroProv = res.Items.Single(i => i.IdLista == 102);
        Assert.Equal("Aceite girasol 900cc caja", mismoProv.Candidatos[0].YaVinculadoCon);
        Assert.Null(otroProv.Candidatos[0].YaVinculadoCon);
    }
}
