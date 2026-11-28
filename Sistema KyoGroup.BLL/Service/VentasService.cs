using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;
using System.Globalization;
using System.Text;

namespace SistemaKyoGroup.BLL.Service;

public class VentasService : IVentasService
{
    private readonly IVentasRepository _repository;
    private readonly IVentasExcelPreviewParser _parser;

    public VentasService(IVentasRepository repository, IVentasExcelPreviewParser parser)
    {
        _repository = repository;
        _parser = parser;
    }

    public async Task<VentasExcelPreviewDto> PrevisualizarAsync(
        Stream stream, string nombreArchivo, int? idLocal)
    {
        var preview = _parser.Parse(stream, nombreArchivo);
        await MarcarIdempotenciaAsync(preview, idLocal);
        return preview;
    }

    public async Task MarcarIdempotenciaAsync(VentasExcelPreviewDto preview, int? idLocal)
    {
        if (preview.Transaccional is null || idLocal is null or <= 0) return;
        var existente = await _repository.BuscarImportacionAsync(idLocal.Value, preview.HashSHA256);
        preview.Transaccional.YaImportado = existente is not null;
        preview.Transaccional.IdImportacionExistente = existente?.Id;
    }

    public async Task<VentaImportacionResultadoDto> ConfirmarImportacionAsync(
        VentaImportacionRequestDto request, int idUsuario, IReadOnlyCollection<int> locales)
    {
        if (idUsuario <= 0) throw new UnauthorizedAccessException("La sesión no es válida.");
        if (request.Preview.Transaccional is not null)
        {
            if (request.IdLocal is null or <= 0)
                throw new InvalidOperationException("Elegí de qué local son estas ventas.");
            if (!locales.Contains(request.IdLocal.Value))
                throw new UnauthorizedAccessException("No tenés asignado ese local. Elegí uno de tus locales o pedile al administrador que te lo asigne.");
            return await _repository.ConfirmarDetalleAsync(
                request.Preview.Transaccional, request.IdLocal.Value, idUsuario, request.ReemplazarSiExiste);
        }

        if (request.Preview.Consolidado is null)
            throw new InvalidOperationException("No se pudo leer el archivo. Volvé a cargarlo.");

        var mapa = await ResolverLocalesAsync(request.Preview.Consolidado, request.MapaLocales, locales);
        return await _repository.ConfirmarConsolidadoAsync(
            request.Preview.Consolidado, mapa, idUsuario, request.ReemplazarSiExiste);
    }

    public Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales) =>
        _repository.HistorialAsync(Pagina(pagina), Tamano(tamano), idLocal, desde, hasta, locales);

    public Task<VentaPaginaDto<VentaOperacionListItemDto>> OperacionesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar, IReadOnlyCollection<int> locales) =>
        _repository.OperacionesAsync(Pagina(pagina), Tamano(tamano), idLocal, desde, hasta, buscar, locales);

    public Task<GridResult<VentaTransaccionalListItemDto>> HistorialGridAsync(
        GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales) =>
        _repository.HistorialGridAsync(query, idLocal, desde, hasta, locales);

    public Task<GridResultConResumen<VentaOperacionListItemDto, VentaOperacionesResumenDto>> OperacionesGridAsync(
        GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales) =>
        _repository.OperacionesGridAsync(query, idLocal, desde, hasta, locales);

    public Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id, IReadOnlyCollection<int> locales) =>
        _repository.ObtenerOperacionAsync(id, locales);

    public Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.DashboardAsync(idLocal, desde.Date, hasta.Date, locales);

    public Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.SerieDiariaAsync(idLocal, desde.Date, hasta.Date, locales);

    public Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.CanalesAsync(idLocal, desde.Date, hasta.Date, locales);

    public Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.MediosAsync(idLocal, desde.Date, hasta.Date, locales);

    public Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.LocalesAsync(desde.Date, hasta.Date, locales);

    public Task<VentaClienteRankingDto> RankingClientesAsync(
        int pagina, int tamano, int? idLocal, DateTime desde, DateTime hasta,
        string? buscar, string? orden, IReadOnlyCollection<int> locales) =>
        _repository.RankingClientesAsync(Pagina(pagina), Tamano(tamano), idLocal, desde.Date, hasta.Date, buscar, orden, locales);

    public Task<VentaPaginaDto<VentaOperacionListItemDto>> RankingClienteVentasAsync(
        string clave, int pagina, int tamano, int? idLocal, DateTime desde, DateTime hasta,
        IReadOnlyCollection<int> locales) =>
        _repository.RankingClienteVentasAsync(clave, Pagina(pagina), Tamano(tamano), idLocal, desde.Date, hasta.Date, locales);

    public Task<GridResultConResumen<VentaConciliacionDto, VentaControlDiarioDto>> ConciliacionesGridAsync(
        GridQuery query, int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.ConciliacionesGridAsync(query, idLocal, desde.Date, hasta.Date, locales);

    public Task<GridResultConResumen<VentaAjusteDto, VentaDiferenciasCobroDto>> AjustesGridAsync(
        GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales) =>
        _repository.AjustesGridAsync(query, idLocal, desde, hasta, locales);

    public Task<VentaControlDiarioDto> ConciliacionesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales) =>
        _repository.ConciliacionesAsync(idLocal, desde.Date, hasta.Date, locales);

    public Task<VentaDiferenciasCobroDto> AjustesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int> locales) =>
        _repository.AjustesAsync(Pagina(pagina), Tamano(tamano), idLocal, desde, hasta, estado, locales);

    public Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(
        int pagina, int tamano, int? idLocal, string? estado, string? severidad, IReadOnlyCollection<int> locales) =>
        _repository.IncidenciasAsync(Pagina(pagina), Tamano(tamano), idLocal, estado, severidad, locales);

    public Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario, IReadOnlyCollection<int> locales) =>
        _repository.ResolverIncidenciaAsync(id, estado, idUsuario, locales);

    public Task<bool> EliminarImportacionAsync(int id, int idUsuario, IReadOnlyCollection<int> locales) =>
        _repository.EliminarImportacionAsync(id, idUsuario, locales);

    public Task<bool> EliminarOperacionAsync(long id, int idUsuario, IReadOnlyCollection<int> locales) =>
        _repository.EliminarOperacionAsync(id, idUsuario, locales);

    public Task<VentaEliminacionMasivaDto> EliminarImportacionesMasivoAsync(IReadOnlyCollection<int> ids, int idUsuario, IReadOnlyCollection<int> locales) =>
        _repository.EliminarImportacionesMasivoAsync(ids, idUsuario, locales);

    public Task<VentaEliminacionMasivaDto> EliminarOperacionesMasivoAsync(IReadOnlyCollection<long> ids, int idUsuario, IReadOnlyCollection<int> locales) =>
        _repository.EliminarOperacionesMasivoAsync(ids, idUsuario, locales);

    private async Task<Dictionary<string, int>> ResolverLocalesAsync(
        VentaConsolidadaPreviewDto preview, IReadOnlyDictionary<string, int> solicitado, IReadOnlyCollection<int> permitidos)
    {
        var locales = await _repository.ListarLocalesAsync();
        var porId = locales.ToDictionary(x => x.Id);
        var porNombre = locales
            .Where(x => !string.IsNullOrWhiteSpace(x.Nombre))
            .GroupBy(x => NormalizarLocal(x.Nombre))
            .ToDictionary(x => x.Key, x => x.First());
        var request = solicitado
            .GroupBy(x => NormalizarLocal(x.Key))
            .ToDictionary(x => x.Key, x => x.Last().Value);
        var origenes = preview.Snapshots.Select(x => x.LocalOrigen)
            .Concat(preview.Ajustes.Select(x => x.LocalOrigen))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var origen in origenes)
        {
            var normalizado = NormalizarLocal(origen);
            if (request.TryGetValue(normalizado, out var idSolicitado))
            {
                // Id 0 = el usuario eligió explícitamente no cargar las ventas de este local.
                if (idSolicitado <= 0) continue;
                if (!porId.ContainsKey(idSolicitado))
                    throw new InvalidOperationException($"El local indicado para '{origen}' no existe.");
                result[origen!] = idSolicitado;
                continue;
            }

            if (porNombre.TryGetValue(normalizado, out var exacto))
            {
                result[origen!] = exacto.Id;
                continue;
            }

            var candidatos = porNombre.Where(x =>
                    x.Key.Contains(normalizado, StringComparison.Ordinal) ||
                    normalizado.Contains(x.Key, StringComparison.Ordinal))
                .Select(x => x.Value).DistinctBy(x => x.Id).ToList();
            if (candidatos.Count == 1)
            {
                result[origen!] = candidatos[0].Id;
                continue;
            }
            throw new InvalidOperationException(
                $"No sabemos a qué local corresponde «{origen}». Elegilo en la lista de locales y confirmá de nuevo.");
        }
        if (result.Count == 0)
            throw new InvalidOperationException("Elegí al menos un local del archivo para poder cargarlo.");
        var noAsignado = result.FirstOrDefault(x => !permitidos.Contains(x.Value));
        if (noAsignado.Key is not null)
            throw new UnauthorizedAccessException(
                $"No tenés asignado el local {porId.GetValueOrDefault(noAsignado.Value)?.Nombre ?? noAsignado.Key}. Sacalo de los locales a cargar o pedile al administrador que te lo asigne.");
        return result;
    }

    private static string NormalizarLocal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var text = string.Concat(decomposed.Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)));
        // Se repite hasta que no quede ningún prefijo (p. ej. "Kyo Local Elcano").
        for (var otra = true; otra;)
        {
            otra = false;
            foreach (var prefijo in new[] { "local", "sucursal", "sushi", "kyogroup", "kyo" })
                if (text.StartsWith(prefijo, StringComparison.Ordinal) && text.Length > prefijo.Length)
                {
                    text = text[prefijo.Length..];
                    otra = true;
                }
        }
        return text;
    }

    private static int Pagina(int pagina) => Math.Max(1, pagina);
    private static int Tamano(int tamano) => Math.Clamp(tamano <= 0 ? 25 : tamano, 1, 200);
}
