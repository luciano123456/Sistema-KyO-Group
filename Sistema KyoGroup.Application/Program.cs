using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SistemaKyoGroup.Application.Configuration;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.DAL.Contracts;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

var builder = WebApplication.CreateBuilder(args);

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

builder.Services.AddMemoryCache();
builder.Services.AddScoped<SistemaKyoGroup.Application.RecetasImport.RecetasImportService>();
builder.Services.AddScoped<SistemaKyoGroup.Application.ListaPrecios.ListaPreciosImportService>();
builder.Services.AddScoped<SistemaKyoGroup.Application.ComprasFactura.ComprasAdjuntosService>();
// Solo Gzip: Brotli venía con Content-Encoding: br inválido → ERR_CONTENT_DECODING_FAILED en Chrome
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Clear();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

builder.Services.AddControllersWithViews()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        o.JsonSerializerOptions.PropertyNamingPolicy = null;
    })
    .AddRazorRuntimeCompilation();

builder.Services.AddDbContextPool<SistemaKyoGroupContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("SistemaDB"), sql =>
    {
        // Importaciones de cientos de líneas: menos viajes a SQL por lote.
        sql.MaxBatchSize(200);
    }));

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddRazorPages().AddRazorRuntimeCompilation();
}
else
{
    builder.Services.AddRazorPages();
}

// Registrar repositorios y servicios
builder.Services.AddScoped<IUsuariosRepository<User>, UsuariosRepository>();
builder.Services.AddScoped<IUsuariosService, UsuariosService>();

builder.Services.AddScoped<IEstadosUsuariosRepository<EstadosUsuario>, EstadosUsuariosRepository>();
builder.Services.AddScoped<IEstadosUsuariosService, EstadosUsuariosService>();

builder.Services.AddScoped<IRolesRepository<Rol>, RolesRepository>();
builder.Services.AddScoped<IRolesService, RolesService>();

builder.Services.AddScoped<ILoginRepository<User>, LoginRepository>();
builder.Services.AddScoped<ILoginService, LoginService>();

builder.Services.AddScoped<ILocalesRepository<Local>, LocalesRepository>();
builder.Services.AddScoped<ILocalesService, LocalesService>();

builder.Services.AddScoped<IUnidadesNegocioRepository<UnidadesNegocio>, UnidadesNegocioRepository>();
builder.Services.AddScoped<IUnidadesNegocioService, UnidadesNegociosService>();

builder.Services.AddScoped<IProveedoresRepository<Proveedor>, ProveedoresRepository>();
builder.Services.AddScoped<IProveedoresService, ProveedoresService>();
builder.Services.AddScoped<IProveedoresRubrosRepository, ProveedoresRubrosRepository>();
builder.Services.AddScoped<IProveedoresRubrosService, ProveedoresRubrosService>();
builder.Services.AddScoped<IProveedorCatalogoRepository<ProveedorSubrubro>>(sp =>
    new ProveedorCatalogoRepository<ProveedorSubrubro>(
        sp.GetRequiredService<SistemaKyoGroupContext>(),
        db => db.ProveedoresSubrubros,
        p => p.IdSubrubro,
        EntidadHistorialHelper.ProveedorSubrubro,
        "subrubro de proveedor"));
builder.Services.AddScoped<IProveedorCatalogoService<ProveedorSubrubro>, ProveedorCatalogoService<ProveedorSubrubro>>();
builder.Services.AddScoped<IProveedorCatalogoRepository<ProveedorFormaPago>>(sp =>
    new ProveedorCatalogoRepository<ProveedorFormaPago>(
        sp.GetRequiredService<SistemaKyoGroupContext>(),
        db => db.ProveedoresFormasPago,
        p => p.IdFormaPago,
        EntidadHistorialHelper.ProveedorFormaPago,
        "forma de pago"));
builder.Services.AddScoped<IProveedorCatalogoService<ProveedorFormaPago>, ProveedorCatalogoService<ProveedorFormaPago>>();

builder.Services.AddScoped<IInsumosCategoriaRepository<InsumosCategoria>, InsumosCategoriaRepository>();
builder.Services.AddScoped<IInsumosCategoriaService, InsumosCategoriaService>();
builder.Services.AddScoped<IInsumosTipoRepository, InsumosTipoRepository>();
builder.Services.AddScoped<IInsumosTipoService, InsumosTipoService>();

builder.Services.AddScoped<IInsumoRepository<Insumo>, InsumoRepository>();
builder.Services.AddScoped<IInsumoService, InsumoService>();

builder.Services.AddScoped<IProveedoresInsumosRepository<ProveedoresInsumosLista>, ProveedoresInsumosRepository>();
builder.Services.AddScoped<IProveedoresInsumoservice, ProveedoresInsumoservice>();


builder.Services.AddScoped<IUnidadesMedidaRepository<UnidadesMedida>, UnidadesMedidaRepository>();
builder.Services.AddScoped<IUnidadesMedidaService, UnidadesMedidaService>();

builder.Services.AddScoped<IRubrosRepository<Rubro>, RubrosRepository>();
builder.Services.AddScoped<IRubrosService, RubrosService>();

builder.Services.AddScoped<ISubRecetasCategoriaRepository<SubRecetasCategoria>, SubRecetasCategoriaRepository>();
builder.Services.AddScoped<ISubRecetasCategoriaService, SubRecetasCategoriaService>();

builder.Services.AddScoped<ISubRecetaRepository<SubReceta>, SubRecetaRepository>();
builder.Services.AddScoped<ISubRecetaService, SubRecetaService>();

builder.Services.AddScoped<IRecetasCategoriaRepository<RecetasCategoria>, RecetasCategoriaRepository>();
builder.Services.AddScoped<IRecetasCategoriaService, RecetasCategoriaService>();

builder.Services.AddScoped<IRecetaRepository<Receta>, RecetaRepository>();
builder.Services.AddScoped<IRecetaService, RecetaService>();

builder.Services.AddScoped<IOrdenCompraRepository<OrdenesCompra>, OrdenCompraRepository>();
builder.Services.AddScoped<IOrdenCompraService, OrdenCompraService>();


builder.Services.AddScoped<IOrdenesComprasEstadoRepository<OrdenesComprasEstado>, OrdenesComprasEstadoRepository>();
builder.Services.AddScoped<IOrdenesComprasEstadoservice, OrdenesComprasEstadoService>();

builder.Services.AddScoped<IOrdenesComprasInsumoEstadoRepository<OrdenesComprasInsumosEstado>, OrdenesComprasInsumosEstadoRepository>();
builder.Services.AddScoped<IOrdenesComprasInsumosEstadoservice, OrdenesComprasInsumosEstadoService>();

builder.Services.AddScoped<ICompraRepository<Compra>, CompraRepository>();
builder.Services.AddScoped<ICompraService, CompraService>();

builder.Services.AddScoped<IProveedoresCuentaCorrienteRepository, ProveedoresCuentaCorrienteRepository>();
builder.Services.AddScoped<IProveedoresCuentaCorrienteService, ProveedoresCuentaCorrienteService>();
builder.Services.AddScoped<SistemaKyoGroup.DAL.Contracts.IProveedoresCuentaCorrienteCompraSync>(sp =>
    (SistemaKyoGroup.DAL.Contracts.IProveedoresCuentaCorrienteCompraSync)sp.GetRequiredService<IProveedoresCuentaCorrienteService>());

builder.Services.AddScoped<SistemaKyoGroup.DAL.Contracts.ICostoPropagacionService, CostoPropagacionService>();
builder.Services.AddScoped<SistemaKyoGroup.BLL.Service.ICostoPropagacionService, CostoPropagacionService>();
builder.Services.AddScoped<IAnalisisDatosRepository, AnalisisDatosRepository>();
builder.Services.AddScoped<IAnalisisDatosService, AnalisisDatosService>();
builder.Services.AddScoped<ILocalesAsignadosRepository, LocalesAsignadosRepository>();
builder.Services.AddScoped<ILocalesAsignadosService, LocalesAsignadosService>();
builder.Services.AddScoped<IRankingVentasRepository, RankingVentasRepository>();
builder.Services.AddScoped<IRankingVentasService, RankingVentasService>();
builder.Services.AddScoped<IVentasRepository, VentasRepository>();
builder.Services.AddScoped<IVentasExcelPreviewParser, SistemaKyoGroup.Application.Helpers.VentasExcelPreviewParser>();
builder.Services.AddScoped<IVentasService, VentasService>();
// Carga de varios Excel de ventas en segundo plano (sigue aunque la persona cambie de pantalla).
builder.Services.AddSingleton<SistemaKyoGroup.Application.Services.VentasImportacionCola>();
builder.Services.AddSingleton<SistemaKyoGroup.Application.Services.IVentasImportacionCola>(sp =>
    sp.GetRequiredService<SistemaKyoGroup.Application.Services.VentasImportacionCola>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<SistemaKyoGroup.Application.Services.VentasImportacionCola>());
builder.Services.AddScoped<ICuentasRepository, CuentasRepository>();
builder.Services.AddScoped<ICuentasService, CuentasService>();

// Tesorería: libro de caja, gastos y sus catálogos
builder.Services.AddScoped<ICajasRepository, CajasRepository>();
builder.Services.AddScoped<ICajasService, CajasService>();
builder.Services.AddScoped<IGastosRepository, GastosRepository>();
builder.Services.AddScoped<IGastosService, GastosService>();
builder.Services.AddScoped<ITesoreriaService, TesoreriaService>();
builder.Services.AddScoped<IGastosCategoriasRepository, GastosCategoriasRepository>();
builder.Services.AddScoped<IGastosCategoriasService, GastosCategoriasService>();
builder.Services.AddScoped<IMediosPagoRepository, MediosPagoRepository>();
builder.Services.AddScoped<IMediosPagoService, MediosPagoService>();
builder.Services.AddScoped<ICuentasTiposRepository, CuentasTiposRepository>();
builder.Services.AddScoped<ICuentasTiposService, CuentasTiposService>();
builder.Services.AddScoped<IUsuariosConexionesRepository, UsuariosConexionesRepository>();
builder.Services.AddScoped<IUsuariosConexionesService, UsuariosConexionesService>();
builder.Services.AddScoped<IStockRepository, StockRepository>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<IStockInventarioSync>(sp => (IStockInventarioSync)sp.GetRequiredService<IStockService>());
builder.Services.AddScoped<IPedidosRepository, PedidosRepository>();
builder.Services.AddScoped<IPedidosService, PedidosService>();

var sessionSettings = new SessionSettings();
builder.Configuration.GetSection("SessionSettings").Bind(sessionSettings);
if (sessionSettings.GetDuration() <= TimeSpan.Zero)
{
    throw new InvalidOperationException(
        "Configure SessionSettings:DurationHours y/o SessionSettings:DurationMinutes en appsettings.json");
}
builder.Services.AddSingleton(sessionSettings);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["JwtSettings:SecretKey"]))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .Build();
});

var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var ct = context.Response.ContentType;
        if (string.IsNullOrEmpty(ct))
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            return Task.CompletedTask;
        }

        if (!ct.Contains("charset", StringComparison.OrdinalIgnoreCase)
            && (ct.StartsWith("text/html", StringComparison.OrdinalIgnoreCase)
                || ct.StartsWith("text/css", StringComparison.OrdinalIgnoreCase)
                || ct.StartsWith("text/javascript", StringComparison.OrdinalIgnoreCase)
                || ct.StartsWith("application/javascript", StringComparison.OrdinalIgnoreCase)
                || ct.StartsWith("application/json", StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.ContentType = ct + "; charset=utf-8";
        }

        return Task.CompletedTask;
    });

    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Login/Error");
    app.UseHsts();
}

app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var name = ctx.File.Name;
        if (name.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".woff", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
        }
    }
});

app.UseRouting();

app.UseAuthentication();
app.Use(async (ctx, next) =>
{
    var claim = ctx.User?.FindFirst("Id")?.Value;
    if (int.TryParse(claim, out var uid) && uid > 0)
        EntidadHistorialHelper.SetCurrentUserId(uid);
    await next();
});
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "login",
    pattern: "Login/{action=Index}",
    defaults: new { controller = "Login", action = "Index" });

app.MapGet("/Dashboard", () => Results.Redirect("/Proveedores"));
app.MapGet("/Dashboard/Index", () => Results.Redirect("/Proveedores"));

app.Run();
