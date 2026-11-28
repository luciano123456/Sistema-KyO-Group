using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Tests;

public class LocalesAsignadosRepositoryTests
{
    [Fact]
    public async Task SinLocalesElegidos_VeTodosLosDeSuUnidad()
    {
        await using var db = await ContextoConLocales();
        db.UsuariosUnidadesNegocios.Add(new UsuariosUnidadesNegocio { IdUsuario = 1, IdUnidadNegocio = 2 });
        await db.SaveChangesAsync();

        var ids = await new LocalesAsignadosRepository(db).IdsAsync(1);

        Assert.Equal(new[] { 3, 11, 12 }, ids.OrderBy(x => x));
    }

    [Fact]
    public async Task ConLocalesElegidos_VeSoloEsosDeEsaUnidad_YTodosDeLaOtra()
    {
        await using var db = await ContextoConLocales();
        db.UsuariosUnidadesNegocios.AddRange(
            new UsuariosUnidadesNegocio { IdUsuario = 1, IdUnidadNegocio = 2 },
            new UsuariosUnidadesNegocio { IdUsuario = 1, IdUnidadNegocio = 5 });
        db.UsuariosLocales.Add(new UsuariosLocal { IdUsuario = 1, IdLocal = 11 });
        await db.SaveChangesAsync();

        var ids = await new LocalesAsignadosRepository(db).IdsAsync(1);

        Assert.Equal(new[] { 11, 20 }, ids.OrderBy(x => x));
    }

    [Fact]
    public async Task SinUnidades_NoVeNingunLocal()
    {
        await using var db = await ContextoConLocales();
        db.UsuariosLocales.Add(new UsuariosLocal { IdUsuario = 1, IdLocal = 11 });
        await db.SaveChangesAsync();

        Assert.Empty(await new LocalesAsignadosRepository(db).IdsAsync(1));
    }

    [Fact]
    public async Task OtroUsuario_NoCambiaLoQueVeElPrimero()
    {
        await using var db = await ContextoConLocales();
        db.UsuariosUnidadesNegocios.AddRange(
            new UsuariosUnidadesNegocio { IdUsuario = 1, IdUnidadNegocio = 2 },
            new UsuariosUnidadesNegocio { IdUsuario = 2, IdUnidadNegocio = 2 });
        db.UsuariosLocales.Add(new UsuariosLocal { IdUsuario = 2, IdLocal = 3 });
        await db.SaveChangesAsync();
        var repository = new LocalesAsignadosRepository(db);

        Assert.Equal(new[] { 3, 11, 12 }, (await repository.IdsAsync(1)).OrderBy(x => x));
        var lista = await repository.ListarAsync(2);
        var local = Assert.Single(lista);
        Assert.Equal(3, local.Id);
        Assert.Equal("Unidad 2", local.IdUnidadNegocioNavigation?.Nombre);
    }

    private static async Task<SistemaKyoGroupContext> ContextoConLocales()
    {
        var db = new SistemaKyoGroupContext(new DbContextOptionsBuilder<SistemaKyoGroupContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        db.UnidadesNegocios.AddRange(
            new UnidadesNegocio { Id = 2, Nombre = "Unidad 2" },
            new UnidadesNegocio { Id = 5, Nombre = "Unidad 5" });
        db.Locales.AddRange(
            new Local { Id = 3, Nombre = "Elcano", IdUnidadNegocio = 2 },
            new Local { Id = 11, Nombre = "Charcas", IdUnidadNegocio = 2 },
            new Local { Id = 12, Nombre = "Cañitas", IdUnidadNegocio = 2 },
            new Local { Id = 20, Nombre = "Otro", IdUnidadNegocio = 5 },
            new Local { Id = 30, Nombre = "Sin unidad" });
        await db.SaveChangesAsync();
        return db;
    }
}
