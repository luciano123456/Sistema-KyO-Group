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
        VentaImportacionRequestDto request, int idUsuario)
    {
        if (idUsuario <= 0) throw new UnauthorizedAccessException("La sesión no es válida.");
        if (request.Preview.Transaccional is not null)
        {
            if (request.IdLocal is null or <= 0)
                throw new InvalidOperationException("Elegí de qué local son estas ventas.");
            return await _repository.ConfirmarDetalleAsync(
                request.Preview.Transaccional, request.IdLocal.Value, idUsuario, request.ReemplazarSiExiste);
        }

        if (request.Preview.Consolidado is null)
            throw new InvalidOperationException("No se pudo leer el archivo. Volvé a cargarlo.");

        var mapa = await ResolverLocalesAsync(request.Preview.Consolidado, request.MapaLocales);
        return await _repository.ConfirmarConsolidadoAsync(
            request.Preview.Consolidado, mapa, idUsuario, request.ReemplazarSiExiste);
    }

    public Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta) =>
        _repository.HistorialAsync(Pagina(pagina), Tamano(tamano), idLocal, desde, hasta);

    public Task<VentaPaginaDto<VentaOperacionListItemDto>> OperacionesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar) =>
        _repository.OperacionesAsync(Pagina(pagina), Tamano(tamano), idLocal, desde, hasta, buscar);

    public Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id) =>
        _repository.ObtenerOperacionAsync(id);

    public Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta) =>
        _repository.DashboardAsync(idLocal, desde.Date, hasta.Date);

    public Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta) =>
        _repository.SerieDiariaAsync(idLocal, desde.Date, hasta.Date);

    public Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta) =>
        _repository.CanalesAsync(idLocal, desde.Date, hasta.Date);

    public Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta) =>
        _repository.MediosAsync(idLocal, desde.Date, hasta.Date);

    public Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta) =>
        _repository.LocalesAsync(desde.Date, hasta.Date);

    public Task<List<VentaConciliacionDto>> ConciliacionesAsync(
        int? idLocal, DateTime desde, DateTime hasta, int idUsuario) =>
        _repository.ConciliacionesAsync(idLocal, desde.Date, hasta.Date, idUsuario);

    public Task<VentaPaginaDto<VentaAjusteDto>> AjustesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado) =>
        _repository.AjustesAsync(Pagina(pagina), Tamano(tamano), idLocal, desde, hasta, estado);

    public Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(
        int pagina, int tamano, string? estado, string? severidad) =>
        _repository.IncidenciasAsync(Pagina(pagina), Tamano(tamano), estado, severidad);

    public Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario) =>
        _repository.ResolverIncidenciaAsync(id, estado, idUsuario);

    private async Task<Dictionary<string, int>> ResolverLocalesAsync(
        VentaConsolidadaPreviewDto preview, IReadOnlyDictionary<string, int> solicitado)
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
        return result;
    }

    private static string NormalizarLocal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var text = string.Concat(decomposed.Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)));
        foreach (var prefijo in new[] { "local", "sucursal", "sushi", "kyogroup", "kyo" })
            if (text.StartsWith(prefijo, StringComparison.Ordinal) && text.Length > prefijo.Length)
                text = text[prefijo.Length..];
        return text;
    }

    private static int Pagina(int pagina) => Math.Max(1, pagina);
    private static int Tamano(int tamano) => Math.Clamp(tamano <= 0 ? 25 : tamano, 1, 200);
}
