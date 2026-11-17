using SistemaKyoGroup.DAL.Grid;

using SistemaKyoGroup.DAL.Repository;

using SistemaKyoGroup.Models;

using SistemaKyoGroup.Models.RankingVentas;

using System.Globalization;

using System.Text;

using System.Text.RegularExpressions;



namespace SistemaKyoGroup.BLL.Service;



public class RankingVentasService : IRankingVentasService
{
    private const int MaxArchivosPorLote = 10;
    private const int MaxLineasPorArchivo = 10_000;
    private readonly IRankingVentasRepository _repo;
    private readonly IRubrosRepository<Rubro> _rubros;

    public RankingVentasService(IRankingVentasRepository repo, IRubrosRepository<Rubro> rubros)
    {
        _repo = repo;
        _rubros = rubros;
    }



    public async Task<RankingVentaConfirmBatchResultDto> ConfirmarImportacionAsync(
        IEnumerable<RankingVentaConfirmArchivoDto> archivos,
        int idUsuario,
        bool reemplazarSiExiste,
        bool crearRubrosFaltantes,
        IReadOnlyCollection<int> locales)
    {
        var list = archivos?.Where(a => a != null).ToList() ?? new List<RankingVentaConfirmArchivoDto>();
        if (list.Count == 0)
            return new RankingVentaConfirmBatchResultDto { Ok = false, Mensaje = "Sin archivos para confirmar." };
        if (list.Count > MaxArchivosPorLote)
            return new RankingVentaConfirmBatchResultDto { Ok = false, Mensaje = $"Se permiten hasta {MaxArchivosPorLote} archivos por lote." };
        if (list.Any(a => a.Lineas == null || a.Lineas.Count == 0 || a.Lineas.Count > MaxLineasPorArchivo))
            return new RankingVentaConfirmBatchResultDto { Ok = false, Mensaje = $"Cada archivo debe contener entre 1 y {MaxLineasPorArchivo} líneas." };
        var ajeno = list.FirstOrDefault(a => a.IdLocal > 0 && !locales.Contains(a.IdLocal));
        if (ajeno != null)
            return new RankingVentaConfirmBatchResultDto
            {
                Ok = false,
                Mensaje = $"No tenés asignado el local elegido para «{ajeno.NombreArchivo}». Elegí uno de tus locales; no se guardó nada."
            };

        var nombresRubro = list
            .SelectMany(a => a.Lineas ?? new List<RankingVentaConfirmLineaDto>())
            .Select(l => (l.Rubro ?? "").Trim())
            .Where(r => r.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existentesNorm = (await _rubros.ObtenerNombresNormalizadosAsync()).ToHashSet(StringComparer.Ordinal);
        var faltantes = nombresRubro
            .Where(n => !existentesNorm.Contains(RubrosRepository.NormalizarNombre(n)))
            .ToList();

        if (faltantes.Count > 0 && !crearRubrosFaltantes)
        {
            return new RankingVentaConfirmBatchResultDto
            {
                Ok = false,
                Tipo = "rubrosFaltantes",
                Mensaje = $"Hay {faltantes.Count} rubro(s) que no existen en el sistema.",
                RubrosFaltantes = faltantes
            };
        }

        if (faltantes.Count > 0 && crearRubrosFaltantes)
            await _rubros.CrearSiNoExistenAsync(faltantes);

        // Recargar mapa para anidar IdRubro en memoria (texto ya va en la línea)
        var rubrosDb = await _rubros.ListarAsync();
        var mapRubro = rubrosDb
            .GroupBy(r => RubrosRepository.NormalizarNombre(r.Nombre))
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var results = new List<RankingVentaConfirmResultDto>();
        foreach (var archivo in list)
        {
            try
            {
                // Normalizar nombres de rubro al nombre canónico del catálogo
                foreach (var linea in archivo.Lineas ?? new List<RankingVentaConfirmLineaDto>())
                {
                    var key = RubrosRepository.NormalizarNombre(linea.Rubro);
                    if (key.Length > 0 && mapRubro.TryGetValue(key, out var rubroCat))
                        linea.Rubro = rubroCat.Nombre;
                }
                results.Add(await ConfirmarArchivoAsync(archivo, idUsuario, reemplazarSiExiste));
            }
            catch (Exception)
            {
                results.Add(new RankingVentaConfirmResultDto
                {
                    NombreArchivo = archivo.NombreArchivo ?? "",
                    Ok = false,
                    Error = "No se pudo procesar el archivo."
                });
            }
        }

        var ok = results.Count > 0 && results.Any(r => r.Ok);
        var nuevos = results.Count(r => r.Ok && !r.Reemplazo);
        var actualizados = results.Count(r => r.Ok && r.Reemplazo);
        var errores = results.Count(r => !r.Ok);
        var lineas = results.Where(r => r.Ok).Sum(r => r.Lineas);

        string mensaje;
        if (ok && errores == 0)
        {
            var partes = new List<string>();
            if (faltantes.Count > 0)
                partes.Add($"Se crearon {faltantes.Count} rubro(s)");
            if (nuevos > 0 && actualizados == 0)
                partes.Add(nuevos == 1
                    ? $"se importó 1 archivo de ventas ({lineas} líneas)"
                    : $"se importaron {nuevos} archivos de ventas ({lineas} líneas)");
            else if (actualizados > 0 && nuevos == 0)
                partes.Add(actualizados == 1
                    ? $"se actualizó 1 importación que ya estaba en el sistema ({lineas} líneas)"
                    : $"se actualizaron {actualizados} importaciones que ya estaban en el sistema ({lineas} líneas)");
            else
                partes.Add($"se importaron {nuevos} nuevas y se actualizaron {actualizados} que ya existían ({lineas} líneas en total)");
            mensaje = string.Join("; ", partes) + ".";
            if (mensaje.Length > 0)
                mensaje = char.ToUpper(mensaje[0]) + mensaje[1..];
        }
        else if (ok && errores > 0)
        {
            mensaje = $"Se importaron {nuevos + actualizados} archivo(s) ({lineas} líneas). {errores} no se pudieron procesar.";
        }
        else if (results.Count > 0 && results.All(r => !r.Ok))
        {
            mensaje = results.FirstOrDefault()?.Error
                ?? "No se pudo importar ninguna venta.";
        }
        else
        {
            mensaje = "No había ventas para importar.";
        }

        return new RankingVentaConfirmBatchResultDto
        {
            Ok = ok,
            Mensaje = mensaje,
            Resultados = results,
            Id = results.FirstOrDefault(r => r.Ok)?.Id,
            ArchivosOk = nuevos + actualizados,
            ArchivosNuevos = nuevos,
            ArchivosActualizados = actualizados,
            ArchivosError = errores,
            LineasImportadas = lineas
        };
    }

    public Task<GridResult<RankingVentaImportacionListItem>> ListarPaginado(GridQuery query, DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales)

        => _repo.ListarPaginado(query, desde, hasta, idLocal, idUnidadNegocio, locales);



    public Task<RankingVentaKpiIndexDto> ObtenerKpisIndex(DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales)

        => _repo.ObtenerKpisIndexAsync(desde, hasta, locales);



    public Task<RankingVentaImportacionDetalleDto?> ObtenerDetalle(int id, IReadOnlyCollection<int> locales)

        => _repo.ObtenerDetalleAsync(id, locales);



    public Task<bool> Eliminar(int id, int idUsuario, IReadOnlyCollection<int> locales)

        => _repo.EliminarAsync(id, idUsuario, locales);



    public Task<RankingVentaResumenDto> Resumen(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales)

        => _repo.ObtenerResumenAsync(desde, hasta, idLocal, idUnidadNegocio, locales);



    public Task<List<RankingVentaSeriePunto>> SerieDiaria(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales)

        => _repo.ObtenerSerieDiariaAsync(desde, hasta, idLocal, idUnidadNegocio, locales);



    public Task<List<RankingVentaSeriePunto>> ComparativaLocales(DateTime? desde, DateTime? hasta, int idUnidadNegocio, IReadOnlyCollection<int> locales)

        => _repo.ObtenerComparativaLocalesAsync(desde, hasta, idUnidadNegocio, locales);



    public Task<List<RankingVentaRubroPunto>> PorRubro(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales)

        => _repo.ObtenerPorRubroAsync(desde, hasta, idLocal, idUnidadNegocio, locales);



    public Task<List<RankingVentaTopProducto>> TopProductos(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales, int top = 25)

        => _repo.ObtenerTopProductosAsync(desde, hasta, idLocal, idUnidadNegocio, top, locales);



    public Task<RankingVentaMatrizMensualDto> MatrizMensual(int anio, int mes, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales)

        => _repo.ObtenerMatrizMensualAsync(anio, mes, idLocal, idUnidadNegocio, locales);



    public async Task<RankingVentaPreviewArchivoDto> EnriquecerPreviewAsync(RankingVentaPreviewArchivoDto preview, IReadOnlyCollection<int> permitidos)

    {

        if (!string.IsNullOrEmpty(preview.Error)) return preview;



        var locales = (await _repo.ListarLocalesAsync()).Where(l => permitidos.Contains(l.Id)).ToList();

        SugerirLocalDesdeNombre(preview, locales);



        if (preview.FechaSugerida.HasValue && preview.IdLocalSugerido is > 0)

        {

            var existente = await _repo.ObtenerPorLocalFechaAsync(preview.IdLocalSugerido.Value, preview.FechaSugerida.Value);

            if (existente != null)

            {

                preview.YaExiste = true;

                preview.IdImportacionExistente = existente.Id;

            }

        }



        var recetas = await _repo.MapRecetasPorSkuAsync(preview.IdUnidadNegocioSugerido);

        var insumos = await _repo.MapInsumosPorSkuAsync(preview.IdUnidadNegocioSugerido);

        var temp = 1;

        foreach (var linea in preview.Lineas)

        {

            linea.TempId = temp++;

            AplicarVinculo(linea, recetas, insumos);

            linea.Incluir = linea.Matched;



            var esperado = Math.Round(linea.Cantidad * linea.PrecioUnitario, 2);

            if (linea.Subtotal > 0 && Math.Abs(esperado - linea.Subtotal) > 1m)

                linea.Warning = $"Subtotal distinto de cant×precio ({esperado:0.##})";

        }


        preview.Lineas = preview.Lineas

            .Select((l, i) => (l, i))

            .OrderBy(x => x.l.Matched ? 0 : 1)

            .ThenByDescending(x => x.l.Subtotal)

            .ThenBy(x => x.i)

            .Select(x => x.l)

            .ToList();



        RecalcularTotalesPreview(preview);

        return preview;

    }



    private async Task<RankingVentaConfirmResultDto> ConfirmarArchivoAsync(RankingVentaConfirmArchivoDto archivo, int idUsuario, bool reemplazarSiExiste)

    {

        var result = new RankingVentaConfirmResultDto { NombreArchivo = archivo?.NombreArchivo ?? "" };

        try

        {

        if (archivo == null)

        {

            result.Error = "Archivo inválido.";

            return result;

        }

        if (archivo.IdLocal <= 0)

        {

            result.Error = "Debés seleccionar un local.";

            return result;

        }

        if (archivo.Fecha == default)

        {

            result.Error = "Debés indicar la fecha de venta.";

            return result;

        }

        if (archivo.Fecha.Year is < 2000 or > 2100)
        {
            result.Error = "La fecha de venta está fuera del rango permitido.";
            return result;
        }
        var periodoDesde = archivo.PeriodoDesde == default ? archivo.Fecha.Date : archivo.PeriodoDesde.Date;
        var periodoHasta = archivo.PeriodoHasta == default ? archivo.Fecha.Date : archivo.PeriodoHasta.Date;
        if (periodoDesde > periodoHasta)
        {
            result.Error = "El período desde no puede ser posterior al período hasta.";
            return result;
        }
        var moneda = string.IsNullOrWhiteSpace(archivo.Moneda) ? "ARS" : archivo.Moneda.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(moneda, "^[A-Z]{3}$"))
        {
            result.Error = "La moneda debe tener un código ISO de tres letras.";
            return result;
        }

        if (archivo.Lineas == null || archivo.Lineas.Count == 0)

        {

            result.Error = "No hay líneas para importar.";

            return result;

        }

        if (archivo.Lineas.Count > MaxLineasPorArchivo
            || archivo.Lineas.Any(l => l.Cantidad < 0 || l.PrecioUnitario < 0 || l.Subtotal < 0 || l.CostoUnitarioExcel < 0))
        {
            result.Error = "Las líneas exceden el límite o contienen importes negativos.";
            return result;
        }



        var local = (await _repo.ListarLocalesAsync()).FirstOrDefault(l => l.Id == archivo.IdLocal);

        if (local == null)

        {

            result.Error = "Local inválido.";

            return result;

        }



        var idUn = archivo.IdUnidadNegocio > 0 ? archivo.IdUnidadNegocio : (local.IdUnidadNegocio ?? 0);

        if (idUn <= 0)

        {

            result.Error = "El local no tiene unidad de negocio.";

            return result;

        }



        var idTipo = await _repo.ObtenerIdTipoMaxiRestAsync();

        var recetas = await _repo.MapRecetasPorSkuAsync(idUn);

        var insumos = await _repo.MapInsumosPorSkuAsync(idUn);

        var rubros = (await _rubros.ListarAsync())
            .GroupBy(r => RubrosRepository.NormalizarNombre(r.Nombre))
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);

        var ahora = DateTime.Now;



        var cabecera = new Importacion

        {

            IdTipo = idTipo,

            IdLocal = archivo.IdLocal,

            IdUnidadNegocio = idUn,

            Fecha = archivo.Fecha.Date,

            NombreArchivo = archivo.NombreArchivo ?? "",

            PeriodoDesde = periodoDesde,

            PeriodoHasta = periodoHasta,

            TipoPeriodo = string.IsNullOrWhiteSpace(archivo.TipoPeriodo) ? "Diario" : archivo.TipoPeriodo.Trim(),

            Moneda = moneda,

            HashSHA256 = string.IsNullOrWhiteSpace(archivo.HashSHA256) ? null : archivo.HashSHA256.Trim().ToUpperInvariant(),

            Estado = "Confirmada",

            TotalDeclarado = archivo.TotalDeclarado,

            TotalCalculado = archivo.TotalCalculado != 0 ? archivo.TotalCalculado : archivo.Lineas.Sum(x => x.Subtotal),

            IdUsuario = idUsuario,

            IdUsuarioRegistra = idUsuario,

            FechaRegistra = ahora

        };



        var lineas = new List<ImportacionesReceta>();

        foreach (var src in archivo.Lineas)

        {

            var linea = new ImportacionesReceta

            {

                Codigo = RankingVentasRepository.NormalizeSku(src.Codigo),

                Descripcion = Trunc(src.Descripcion, 250),

                Rubro = Trunc(src.Rubro, 100),

                RubroCodigo = src.RubroCodigo,

                IdRubro = rubros.TryGetValue(RubrosRepository.NormalizarNombre(src.Rubro), out var idRubro)
                    ? idRubro
                    : null,

                Cantidad = Math.Round(src.Cantidad, 2),

                PrecioUnitario = Math.Round(src.PrecioUnitario, 2),

                Subtotal = Math.Round(src.Subtotal > 0 ? src.Subtotal : src.Cantidad * src.PrecioUnitario, 2),

                IdUsuarioRegistra = idUsuario,

                FechaRegistra = ahora,

                IdMovInventario = null,

                IdReceta = null,

                IdInsumo = null,

                Matched = false,

                TipoVinculo = RankingVentaTipoVinculo.Ninguno

            };



            var sku = RankingVentasRepository.NormalizeSku(linea.Codigo);

            if (recetas.TryGetValue(sku, out var receta))

            {

                AplicarRecetaALinea(linea, receta, idUsuario, ahora);

            }

            else if (insumos.TryGetValue(sku, out var insumo))

            {

                AplicarInsumoALinea(linea, insumo, idUsuario, ahora);

            }

            else

            {

                linea.Matched = false;

                linea.IdReceta = null;

                linea.IdInsumo = null;

                linea.TipoVinculo = RankingVentaTipoVinculo.Ninguno;

                linea.CostoUnitario = src.CostoUnitarioExcel;

                linea.SubtotalCosto = Math.Round(src.CostoUnitarioExcel * linea.Cantidad, 2);

                linea.Ganancia = linea.Subtotal - linea.SubtotalCosto;

            }



            lineas.Add(linea);

        }



        var (ok, id, error, reemplazo) = await _repo.GuardarImportacionAsync(cabecera, lineas, reemplazarSiExiste, idUsuario);

        result.Ok = ok;

        result.Id = ok ? id : null;

        result.Error = error;

        result.Reemplazo = reemplazo;

        result.Lineas = ok ? lineas.Count : 0;

        return result;

        }

        catch (Exception)

        {

            result.Ok = false;
            result.Error = "No se pudo procesar el archivo.";

            return result;

        }

    }



    private static void AplicarRecetaALinea(ImportacionesReceta linea, Receta receta, int idUsuario, DateTime ahora)

    {

        linea.Matched = true;

        linea.IdReceta = receta.Id;

        linea.IdInsumo = null;

        linea.TipoVinculo = RankingVentaTipoVinculo.Receta;

        var costoU = receta.CostoUnitario ?? receta.CostoPorcion;

        linea.CostoUnitario = Math.Round(costoU, 2);

        linea.SubtotalCosto = Math.Round(costoU * linea.Cantidad, 2);

        linea.Ganancia = Math.Round(linea.Subtotal - linea.SubtotalCosto, 2);



        foreach (var ri in receta.RecetasInsumos ?? Enumerable.Empty<RecetasInsumo>())

        {

            if (ri.IdInsumo <= 0) continue;

            var cant = Math.Round(ri.Cantidad * linea.Cantidad, 2);

            linea.ImportacionesInsumos.Add(new ImportacionesInsumo

            {

                IdInsumo = ri.IdInsumo,

                Cantidad = cant,

                CostoUnitario = Math.Round(ri.CostoUnitario, 2),

                Subtotal = Math.Round(ri.CostoUnitario * cant, 2),

                IdMovInventario = null,

                IdUsuarioRegistra = idUsuario,

                FechaRegistra = ahora

            });

        }

        foreach (var rs in receta.RecetasSubReceta ?? Enumerable.Empty<RecetasSubReceta>())

        {

            if (rs.IdSubReceta <= 0) continue;

            var cant = Math.Round(rs.Cantidad * linea.Cantidad, 2);

            linea.ImportacionesSubReceta.Add(new ImportacionesSubReceta

            {

                IdSubReceta = rs.IdSubReceta,

                Cantidad = cant,

                CostoUnitario = Math.Round(rs.CostoUnitario, 2),

                Subtotal = Math.Round(rs.CostoUnitario * cant, 2),

                IdMovInventario = null,

                IdUsuarioRegistra = idUsuario,

                FechaRegistra = ahora

            });

        }

    }



    private static void AplicarInsumoALinea(ImportacionesReceta linea, RankingVentaInsumoMatchInfo insumo, int idUsuario, DateTime ahora)

    {

        linea.Matched = true;

        linea.IdReceta = null;

        linea.IdInsumo = insumo.Id;

        linea.TipoVinculo = RankingVentaTipoVinculo.Insumo;

        linea.CostoUnitario = Math.Round(insumo.CostoUnitario, 2);

        linea.SubtotalCosto = Math.Round(insumo.CostoUnitario * linea.Cantidad, 2);

        linea.Ganancia = Math.Round(linea.Subtotal - linea.SubtotalCosto, 2);



        linea.ImportacionesInsumos.Add(new ImportacionesInsumo

        {

            IdInsumo = insumo.Id,

            Cantidad = linea.Cantidad,

            CostoUnitario = Math.Round(insumo.CostoUnitario, 2),

            Subtotal = Math.Round(insumo.CostoUnitario * linea.Cantidad, 2),

            IdMovInventario = null,

            IdUsuarioRegistra = idUsuario,

            FechaRegistra = ahora

        });

    }



    private static void AplicarVinculo(

        RankingVentaPreviewLineaDto linea,

        Dictionary<string, Receta> recetas,

        Dictionary<string, RankingVentaInsumoMatchInfo> insumos)

    {

        var sku = RankingVentasRepository.NormalizeSku(linea.Codigo);

        if (recetas.TryGetValue(sku, out var receta))

        {

            linea.Matched = true;

            linea.IdReceta = receta.Id;

            linea.IdInsumo = null;

            linea.TipoVinculo = RankingVentaTipoVinculo.Receta;

            var costoU = receta.CostoUnitario ?? receta.CostoPorcion;

            linea.CostoUnitarioSistema = costoU;

            linea.SubtotalCosto = Math.Round(costoU * linea.Cantidad, 2);

            linea.Ganancia = linea.Subtotal - linea.SubtotalCosto;

            return;

        }



        if (insumos.TryGetValue(sku, out var insumo))

        {

            linea.Matched = true;

            linea.IdReceta = null;

            linea.IdInsumo = insumo.Id;

            linea.TipoVinculo = RankingVentaTipoVinculo.Insumo;

            linea.CostoUnitarioSistema = insumo.CostoUnitario;

            linea.SubtotalCosto = Math.Round(insumo.CostoUnitario * linea.Cantidad, 2);

            linea.Ganancia = linea.Subtotal - linea.SubtotalCosto;

            return;

        }



        linea.Matched = false;

        linea.IdReceta = null;

        linea.IdInsumo = null;

        linea.TipoVinculo = RankingVentaTipoVinculo.Ninguno;

        linea.CostoUnitarioSistema = linea.CostoUnitarioExcel ?? 0;

        linea.SubtotalCosto = Math.Round((linea.CostoUnitarioExcel ?? 0) * linea.Cantidad, 2);

        linea.Ganancia = linea.Subtotal - linea.SubtotalCosto;

    }



    private static void RecalcularTotalesPreview(RankingVentaPreviewArchivoDto preview)

    {

        var incluidas = preview.Lineas.Where(l => l.Incluir).ToList();

        preview.CantidadLineas = incluidas.Count;

        preview.LineasMatched = incluidas.Count(l => l.Matched);

        preview.TotalVenta = incluidas.Sum(l => l.Subtotal);

        preview.TotalCosto = incluidas.Sum(l => l.SubtotalCosto);

    }



    private static void SugerirLocalDesdeNombre(RankingVentaPreviewArchivoDto preview, List<Local> locales)

    {

        if (preview.IdLocalSugerido is > 0) return;

        var name = Path.GetFileNameWithoutExtension(preview.NombreArchivo ?? "");

        name = Regex.Replace(name, @"\(\d+\)\s*$", "").Trim();

        name = Regex.Replace(name, @"\d{1,2}[-/]\d{1,2}.*$", "").Trim();

        if (string.IsNullOrWhiteSpace(name)) return;



        var norm = Normalize(name);

        var match = locales.FirstOrDefault(l => Normalize(l.Nombre ?? "").Contains(norm) || norm.Contains(Normalize(l.Nombre ?? "")));

        if (match == null)

            match = locales.FirstOrDefault(l => Normalize(l.Nombre ?? "").Split(' ').Any(p => p.Length > 2 && norm.Contains(p)));



        if (match != null)

        {

            preview.IdLocalSugerido = match.Id;

            preview.LocalSugeridoNombre = match.Nombre;

            preview.IdUnidadNegocioSugerido = match.IdUnidadNegocio;

        }

    }



    private static string Normalize(string s)

    {

        if (string.IsNullOrWhiteSpace(s)) return "";

        var form = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder();

        foreach (var c in form)

        {

            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)

                sb.Append(c);

        }

        return sb.ToString().Normalize(NormalizationForm.FormC);

    }



    private static string Trunc(string? v, int max)

    {

        if (string.IsNullOrEmpty(v)) return "";

        return v.Length <= max ? v : v[..max];

    }

}

