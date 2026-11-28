using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Application.ListaPrecios;

// ---------------------------------------------------------------------- DTOs

public sealed class ItemImportacion
{
    public string? Codigo { get; set; }
    public string? Descripcion { get; set; }
    /// <summary>Presentación / envase / formato leído de la lista (si venía en columna aparte).</summary>
    public string? Presentacion { get; set; }
    public decimal Costo { get; set; }
    public decimal Cantidad { get; set; } = 1;
    public decimal PorcDesc { get; set; }
    public decimal CostoUnitario { get; set; }
}

public sealed class ImportacionMasivaRequest
{
    public int IdProveedor { get; set; }
    public List<ItemImportacion> Items { get; set; } = new();
}

public sealed class EstadoItem
{
    /// <summary>n = nuevo, m = modificado, i = sin cambios, d = duplicado dentro del archivo, x = inválido.</summary>
    public string E { get; set; } = "n";
    /// <summary>Costo unitario anterior (si ya existía).</summary>
    public decimal? Ua { get; set; }
    /// <summary>Costo (total) anterior.</summary>
    public decimal? Ca { get; set; }
    /// <summary>Cantidad anterior.</summary>
    public decimal? Qa { get; set; }
    /// <summary>% de descuento anterior.</summary>
    public decimal? Pa { get; set; }
    /// <summary>Código anterior (si ya existía).</summary>
    public string? Ka { get; set; }
    /// <summary>Descripción anterior (si ya existía).</summary>
    public string? Da { get; set; }

    // Valores ya normalizados (exactamente lo que se va a guardar)
    public decimal Nc { get; set; }
    public decimal Nq { get; set; }
    public decimal Np { get; set; }
    public decimal Nu { get; set; }
    /// <summary>Descripción normalizada (incluye presentación si venía aparte).</summary>
    public string? Nd { get; set; }
}

public sealed class PrevisualizacionResultado
{
    public int Nuevos { get; set; }
    public int Modificados { get; set; }
    public int SinCambios { get; set; }
    public int Duplicados { get; set; }
    public int Invalidos { get; set; }
    public int Subas { get; set; }
    public int Bajas { get; set; }
    public decimal PromedioSubaPct { get; set; }
    public decimal PromedioBajaPct { get; set; }
    public int ExistentesNoIncluidos { get; set; }
    public List<EstadoItem> Estados { get; set; } = new();
}

public sealed class ResultadoImportacion
{
    public bool Valor { get; set; }
    public string? Mensaje { get; set; }
    public int IdProveedor { get; set; }
    public string? Proveedor { get; set; }
    public int Nuevos { get; set; }
    public int Actualizados { get; set; }
    public int SinCambios { get; set; }
    public int Duplicados { get; set; }
    public int Invalidos { get; set; }
}

public sealed class CandidatoVinculo
{
    public int IdInsumo { get; set; }
    public string? Sku { get; set; }
    public string Descripcion { get; set; } = "";
    public string? Presentacion { get; set; }
    public int Score { get; set; }
    public string Motivo { get; set; } = "";
    /// <summary>"catalogo" (parecido al insumo) o "alias" (parecido a un ítem ya vinculado de otro proveedor).</summary>
    public string Origen { get; set; } = "catalogo";
    public string? ParecidoA { get; set; }
    /// <summary>Si este proveedor ya tiene OTRO ítem vinculado a este insumo: su descripción (posible duplicado).</summary>
    public string? YaVinculadoCon { get; set; }
}

public sealed class SugerenciaVinculo
{
    public int IdLista { get; set; }
    public int IdProveedor { get; set; }
    public string Proveedor { get; set; } = "";
    public string? Codigo { get; set; }
    public string Descripcion { get; set; } = "";
    /// <summary>Presentación del ítem de lista si se pudo conservar aparte; si no, suele ir dentro de Descripcion.</summary>
    public string? Presentacion { get; set; }
    public decimal CostoUnitario { get; set; }
    /// <summary>Los dos mejores candidatos puntúan casi igual: conviene que una persona elija cuál es.</summary>
    public bool Ambigua { get; set; }
    public List<CandidatoVinculo> Candidatos { get; set; } = new();
}

public sealed class SugerenciasResultado
{
    public int TotalSinVincular { get; set; }
    public int ConSugerencia { get; set; }
    public int SinSugerencia { get; set; }
    public int NoMostradas { get; set; }
    public int InsumosCatalogo { get; set; }
    public List<SugerenciaVinculo> Items { get; set; } = new();
    /// <summary>Ítems sin coincidencia automática (Candidatos vacío): para poder filtrarlos y vincularlos a mano.</summary>
    public List<SugerenciaVinculo> ItemsSinSugerencia { get; set; } = new();
}

public sealed class VinculoItem
{
    public int IdLista { get; set; }
    public int IdInsumo { get; set; }
}

public sealed class VincularLoteRequest
{
    public List<VinculoItem> Items { get; set; } = new();
}

// ---------------------------------------------------------------------- servicio

public sealed class ListaPreciosImportService
{
    private readonly SistemaKyoGroupContext _db;

    public ListaPreciosImportService(SistemaKyoGroupContext db)
    {
        _db = db;
    }

    // ------------------------------------------------------------ normalización

    private sealed class ItemNorm
    {
        public int Index;
        public string? Codigo;
        public string Descripcion = "";
        public string? Presentacion;
        public decimal Costo, Cantidad, PorcDesc, CostoUnitario;
        public string ClaveCodigo = "";
        public string ClaveDesc = "";
        public string Estado = "n";      // x = inválido, d = duplicado
        public int? DuplicadoDe;
    }

    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static string Recortar(string? s, int max)
    {
        var t = (s ?? "").Replace('\u00A0', ' ').Trim();
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ");
        return t.Length <= max ? t : t[..max].TrimEnd();
    }

    private static List<ItemNorm> Normalizar(List<ItemImportacion> items)
    {
        var res = new List<ItemNorm>(items.Count);
        var porClave = new Dictionary<string, ItemNorm>(StringComparer.Ordinal);

        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i] ?? new ItemImportacion();
            var presentacion = string.IsNullOrWhiteSpace(it.Presentacion) ? null : Recortar(it.Presentacion, 80);
            var n = new ItemNorm
            {
                Index = i,
                Codigo = string.IsNullOrWhiteSpace(it.Codigo) ? null : Recortar(it.Codigo, 100),
                // ProveedoresInsumosLista no tiene columna Presentacion: se incorpora a Descripcion al guardar.
                Descripcion = TextoProducto.ComponerParaGuardar(it.Descripcion, presentacion, 150),
                Presentacion = presentacion,
                Cantidad = it.Cantidad > 0 ? it.Cantidad : 1,
                PorcDesc = it.PorcDesc is >= 0 and <= 100 ? it.PorcDesc : 0,
                Costo = it.Costo,
                CostoUnitario = it.CostoUnitario
            };

            // Si falta alguno de los dos, lo derivamos (convención del sistema: unitario = costo / cantidad × (1 − desc))
            var factor = 1 - n.PorcDesc / 100m;
            if (factor <= 0) factor = 1;
            if (n.Costo <= 0 && n.CostoUnitario > 0)
                n.Costo = R2(n.CostoUnitario * n.Cantidad / factor);
            if (n.CostoUnitario <= 0 && n.Costo > 0)
                n.CostoUnitario = n.Costo / n.Cantidad * factor;

            n.Costo = R2(n.Costo);
            n.Cantidad = R2(n.Cantidad);
            n.PorcDesc = R2(n.PorcDesc);
            n.CostoUnitario = R2(n.CostoUnitario);
            n.ClaveCodigo = TextoProducto.ClaveCodigo(n.Codigo);
            n.ClaveDesc = TextoProducto.ClaveDescripcion(n.Descripcion);

            if ((n.Descripcion.Length == 0 && n.Codigo == null) || n.CostoUnitario <= 0 || n.Costo <= 0)
            {
                n.Estado = "x";
                res.Add(n);
                continue;
            }
            if (n.Descripcion.Length == 0) n.Descripcion = n.Codigo!;

            var clave = n.ClaveCodigo.Length > 0 ? "c:" + n.ClaveCodigo : "d:" + n.ClaveDesc;
            if (porClave.TryGetValue(clave, out var previo))
            {
                // El último gana: el anterior queda como duplicado.
                previo.Estado = "d";
                previo.DuplicadoDe = i;
            }
            porClave[clave] = n;
            res.Add(n);
        }
        return res;
    }

    private sealed class Emparejador
    {
        private readonly Dictionary<string, List<ProveedoresInsumosLista>> _porCodigo = new();
        private readonly Dictionary<string, List<ProveedoresInsumosLista>> _porDescSinCodigo = new();
        private readonly Dictionary<string, List<ProveedoresInsumosLista>> _porDesc = new();
        private readonly HashSet<int> _usados = new();

        public Emparejador(IEnumerable<ProveedoresInsumosLista> existentes)
        {
            foreach (var e in existentes.OrderBy(x => x.Id))
            {
                var cc = TextoProducto.ClaveCodigo(e.Codigo);
                var cd = TextoProducto.ClaveDescripcion(e.Descripcion);
                if (cc.Length > 0) Add(_porCodigo, cc, e);
                if (cd.Length > 0)
                {
                    Add(_porDesc, cd, e);
                    if (cc.Length == 0) Add(_porDescSinCodigo, cd, e);
                }
            }
        }

        private static void Add(Dictionary<string, List<ProveedoresInsumosLista>> d, string k, ProveedoresInsumosLista e)
        {
            if (!d.TryGetValue(k, out var l)) d[k] = l = new List<ProveedoresInsumosLista>();
            l.Add(e);
        }

        public ProveedoresInsumosLista? Buscar(ItemNorm it)
        {
            ProveedoresInsumosLista? Primero(Dictionary<string, List<ProveedoresInsumosLista>> d, string k)
            {
                if (k.Length == 0 || !d.TryGetValue(k, out var l)) return null;
                return l.FirstOrDefault(x => !_usados.Contains(x.Id));
            }

            ProveedoresInsumosLista? hit = null;
            if (it.ClaveCodigo.Length > 0)
            {
                hit = Primero(_porCodigo, it.ClaveCodigo) ?? Primero(_porDescSinCodigo, it.ClaveDesc);
            }
            else
            {
                hit = Primero(_porDesc, it.ClaveDesc);
            }
            if (hit != null) _usados.Add(hit.Id);
            return hit;
        }

        public int NoUsados(int total) => total - _usados.Count;
    }

    private static bool Igual(ProveedoresInsumosLista e, ItemNorm n) =>
        R2(e.Costo ?? 0) == n.Costo &&
        R2(e.CostoUnitario) == n.CostoUnitario &&
        R2(e.Cantidad ?? 1) == n.Cantidad &&
        R2(e.PorcDesc ?? 0) == n.PorcDesc &&
        string.Equals((e.Codigo ?? "").Trim(), (n.Codigo ?? "").Trim(), StringComparison.OrdinalIgnoreCase) &&
        string.Equals((e.Descripcion ?? "").Trim(), n.Descripcion, StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------ previsualizar

    public async Task<PrevisualizacionResultado> Previsualizar(int idProveedor, List<ItemImportacion> items)
    {
        var norm = Normalizar(items);
        var existentes = await _db.ProveedoresInsumosListas.AsNoTracking()
            .Where(x => x.IdProveedor == idProveedor).ToListAsync();
        var emp = new Emparejador(existentes);

        var res = new PrevisualizacionResultado();
        var sumaSuba = 0m; var sumaBaja = 0m;

        foreach (var n in norm)
        {
            var est = new EstadoItem { E = n.Estado, Nc = n.Costo, Nq = n.Cantidad, Np = n.PorcDesc, Nu = n.CostoUnitario, Nd = n.Descripcion };
            if (n.Estado == "x") res.Invalidos++;
            else if (n.Estado == "d") res.Duplicados++;
            else
            {
                var hit = emp.Buscar(n);
                if (hit == null) { est.E = "n"; res.Nuevos++; }
                else
                {
                    est.Ua = hit.CostoUnitario;
                    est.Ca = hit.Costo;
                    est.Qa = hit.Cantidad;
                    est.Pa = hit.PorcDesc ?? 0;
                    est.Ka = hit.Codigo;
                    est.Da = hit.Descripcion;
                    if (Igual(hit, n)) { est.E = "i"; res.SinCambios++; }
                    else
                    {
                        est.E = "m"; res.Modificados++;
                        var ant = R2(hit.CostoUnitario);
                        if (ant > 0)
                        {
                            var pct = (n.CostoUnitario - ant) / ant * 100m;
                            if (pct > 0.005m) { res.Subas++; sumaSuba += pct; }
                            else if (pct < -0.005m) { res.Bajas++; sumaBaja += -pct; }
                        }
                    }
                }
            }
            res.Estados.Add(est);
        }

        res.PromedioSubaPct = res.Subas > 0 ? Math.Round(sumaSuba / res.Subas, 2) : 0;
        res.PromedioBajaPct = res.Bajas > 0 ? Math.Round(sumaBaja / res.Bajas, 2) : 0;
        res.ExistentesNoIncluidos = Math.Max(0, emp.NoUsados(existentes.Count));
        return res;
    }

    // ------------------------------------------------------------ importar

    public async Task<ResultadoImportacion> Importar(int idProveedor, List<ItemImportacion> items, int idUsuario)
    {
        var prov = await _db.Proveedores.AsNoTracking().Where(p => p.Id == idProveedor)
            .Select(p => new { p.Id, p.Nombre }).FirstOrDefaultAsync();
        if (prov == null)
            return new ResultadoImportacion { Valor = false, Mensaje = "El proveedor no existe.", IdProveedor = idProveedor };

        var norm = Normalizar(items);
        var validos = norm.Where(n => n.Estado == "n").ToList();
        var resultado = new ResultadoImportacion
        {
            Valor = true,
            IdProveedor = prov.Id,
            Proveedor = prov.Nombre,
            Duplicados = norm.Count(n => n.Estado == "d"),
            Invalidos = norm.Count(n => n.Estado == "x")
        };
        if (validos.Count == 0)
        {
            resultado.Valor = false;
            resultado.Mensaje = "No hay filas válidas para importar.";
            return resultado;
        }

        var nombreUsuario = await ProveedoresInsumosHistorialHelper.NombreUsuarioAsync(_db, idUsuario);
        var ahora = DateTime.Now;

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var existentes = await _db.ProveedoresInsumosListas.Where(x => x.IdProveedor == idProveedor).ToListAsync();
            var emp = new Emparejador(existentes);
            var altas = new List<ProveedoresInsumosLista>();

            foreach (var n in validos)
            {
                var hit = emp.Buscar(n);
                if (hit == null)
                {
                    var alta = new ProveedoresInsumosLista
                    {
                        IdProveedor = idProveedor,
                        Codigo = n.Codigo,
                        Descripcion = n.Descripcion,
                        Costo = n.Costo,
                        Cantidad = n.Cantidad,
                        PorcDesc = n.PorcDesc,
                        CostoUnitario = n.CostoUnitario,
                        FechaActualizacion = ahora,
                        IdUsuarioRegistra = idUsuario > 0 ? idUsuario : null,
                        FechaRegistra = ahora
                    };
                    _db.ProveedoresInsumosListas.Add(alta);
                    altas.Add(alta);
                    resultado.Nuevos++;
                    continue;
                }

                if (Igual(hit, n))
                {
                    hit.FechaActualizacion = ahora;   // confirma vigencia de la lista
                    resultado.SinCambios++;
                    continue;
                }

                var antes = new ProveedoresInsumosLista
                {
                    Id = hit.Id,
                    IdProveedor = hit.IdProveedor,
                    Descripcion = hit.Descripcion,
                    Codigo = hit.Codigo,
                    Costo = hit.Costo,
                    CostoUnitario = hit.CostoUnitario,
                    Cantidad = hit.Cantidad,
                    PorcDesc = hit.PorcDesc
                };

                hit.Descripcion = n.Descripcion;
                if (n.Codigo != null) hit.Codigo = n.Codigo;
                hit.Costo = n.Costo;
                hit.Cantidad = n.Cantidad;
                hit.PorcDesc = n.PorcDesc;
                hit.CostoUnitario = n.CostoUnitario;
                hit.FechaActualizacion = ahora;
                if (idUsuario > 0) { hit.IdUsuarioModifica = idUsuario; hit.FechaModifica = ahora; }

                if (idUsuario > 0)
                    ProveedoresInsumosHistorialHelper.AgregarCambioSiCorresponde(
                        _db, antes, hit, idUsuario, nombreUsuario, ProveedoresInsumosHistorialHelper.OrigenImportacion);
                resultado.Actualizados++;
            }

            await _db.SaveChangesAsync();

            if (idUsuario > 0 && altas.Count > 0)
            {
                foreach (var alta in altas)
                    ProveedoresInsumosHistorialHelper.AgregarCreacion(
                        _db, alta, idUsuario, nombreUsuario, ProveedoresInsumosHistorialHelper.OrigenImportacion);
                await _db.SaveChangesAsync();
            }

            await tx.CommitAsync();
            return resultado;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            resultado.Valor = false;
            resultado.Nuevos = resultado.Actualizados = resultado.SinCambios = 0;
            resultado.Mensaje = "No se pudo importar: " + (ex.InnerException?.Message ?? ex.Message);
            return resultado;
        }
    }

    // ------------------------------------------------------------ vinculación inteligente

    /// <summary>
    /// Ambigua = los dos mejores candidatos (insumos distintos) puntúan casi igual y ninguno es un calce exacto de código.
    /// Los puntajes vienen ordenados de mayor a menor.
    /// </summary>
    public static bool EsAmbigua(IReadOnlyList<int> scoresOrdenados, int margen = 5)
        => scoresOrdenados.Count >= 2 && scoresOrdenados[0] < 100 && scoresOrdenados[0] - scoresOrdenados[1] <= margen;

    public async Task<SugerenciasResultado> SugerirVinculos(int idProveedor, int minScore, int take)
    {
        minScore = Math.Clamp(minScore, 30, 100);
        take = Math.Clamp(take, 50, 5000);

        var sinVincular = await _db.ProveedoresInsumosListas.AsNoTracking()
            .Where(l => !l.InsumosProveedores.Any() && (idProveedor <= 0 || l.IdProveedor == idProveedor))
            .Select(l => new
            {
                l.Id,
                l.IdProveedor,
                Proveedor = l.IdProveedorNavigation.Nombre,
                l.Codigo,
                l.Descripcion,
                l.CostoUnitario
            })
            .ToListAsync();

        var res = new SugerenciasResultado { TotalSinVincular = sinVincular.Count };
        if (sinVincular.Count == 0) return res;

        // Presentación del catálogo vive en Insumos_Ficha (Insumo.Presentacion es not-mapped).
        var catalogo = await _db.Insumos.AsNoTracking()
            .Where(i => i.Activo)
            .Select(i => new
            {
                i.Id,
                i.Sku,
                i.Descripcion,
                Presentacion = i.Ficha != null ? i.Ficha.Presentacion : null
            })
            .ToListAsync();
        res.InsumosCatalogo = catalogo.Count;
        var info = catalogo.ToDictionary(i => i.Id, i => i);

        var docs = new List<DocProducto>(catalogo.Count * 2);
        foreach (var i in catalogo)
        {
            docs.Add(new DocProducto
            {
                Id = i.Id,
                Codigo = i.Sku,
                Texto = TextoProducto.Combinar(i.Descripcion, i.Presentacion),
                Origen = "catalogo"
            });
        }

        // Lo que ya vinculaste enseña: ítems de listas de otros proveedores atados a un insumo funcionan como "sinónimos".
        var alias = await _db.InsumosProveedores.AsNoTracking()
            .Where(ip => ip.IdListaProveedorNavigation != null)
            .Select(ip => new
            {
                ip.IdInsumo,
                ip.IdProveedor,
                Desc = ip.IdListaProveedorNavigation.Descripcion,
                Prov = ip.IdProveedorNavigation.Nombre
            })
            .ToListAsync();

        // Qué ítem de cada proveedor ya está vinculado a cada insumo: sirve para avisar si se propone otro igual.
        var vinculadoPorProveedor = new Dictionary<(int Proveedor, int Insumo), string>();
        foreach (var a in alias)
            vinculadoPorProveedor.TryAdd((a.IdProveedor, a.IdInsumo), a.Desc ?? "");
        foreach (var a in alias.Where(a => info.ContainsKey(a.IdInsumo)))
        {
            var textoCat = TextoProducto.Combinar(info[a.IdInsumo].Descripcion, info[a.IdInsumo].Presentacion);
            if (string.Equals(TextoProducto.ClaveDescripcion(a.Desc), TextoProducto.ClaveDescripcion(textoCat), StringComparison.Ordinal))
                continue;
            docs.Add(new DocProducto
            {
                Id = a.IdInsumo,
                Texto = a.Desc ?? "",
                Origen = "alias",
                OrigenDetalle = a.Prov
            });
        }

        var indice = new IndiceProductos(docs);

        var calculados = new SugerenciaVinculo[sinVincular.Count];
        Parallel.For(0, sinVincular.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, k =>
        {
            var l = sinVincular[k];
            // La descripción de lista ya puede traer la presentación incorporada al importar.
            var cands = indice.Buscar(l.Descripcion ?? "", l.Codigo, 3, minScore);
            calculados[k] = new SugerenciaVinculo
            {
                IdLista = l.Id,
                IdProveedor = l.IdProveedor,
                Proveedor = l.Proveedor ?? "",
                Codigo = l.Codigo,
                Descripcion = l.Descripcion ?? "",
                CostoUnitario = l.CostoUnitario,
                Ambigua = EsAmbigua(cands.Select(x => x.Score).ToList()),
                Candidatos = cands.Select(c =>
                {
                    var ins = info[c.Id];
                    var esAlias = c.Origen == "alias";
                    return new CandidatoVinculo
                    {
                        IdInsumo = c.Id,
                        Sku = ins.Sku,
                        Descripcion = ins.Descripcion ?? "",
                        Presentacion = ins.Presentacion,
                        Score = c.Score,
                        Motivo = esAlias ? $"parecido a «{c.Texto}» de {c.OrigenDetalle} (ya vinculado)" : c.Motivo,
                        Origen = c.Origen,
                        ParecidoA = esAlias ? c.Texto : null,
                        YaVinculadoCon = vinculadoPorProveedor.TryGetValue((l.IdProveedor, c.Id), out var yaVinculado) ? yaVinculado : null
                    };
                }).ToList()
            };
        });

        var conSug = calculados.Where(c => c.Candidatos.Count > 0)
            .OrderByDescending(c => c.Candidatos[0].Score)
            .ThenBy(c => c.Descripcion).ToList();
        var sinSug = calculados.Where(c => c.Candidatos.Count == 0).OrderBy(c => c.Descripcion).ToList();

        res.ConSugerencia = conSug.Count;
        res.SinSugerencia = sinSug.Count;

        var lista = conSug.Take(take).ToList();
        res.NoMostradas = Math.Max(0, conSug.Count - lista.Count);
        res.Items = lista;
        res.ItemsSinSugerencia = sinSug.Take(take).ToList();
        return res;
    }

    public async Task<(int vinculados, int yaExistian, int invalidos)> VincularLote(List<VinculoItem> items)
    {
        var pares = items
            .Where(i => i.IdLista > 0 && i.IdInsumo > 0)
            .GroupBy(i => i.IdLista)
            .Select(g => g.Last())
            .ToList();
        var invalidos = items.Count - pares.Count;
        if (pares.Count == 0) return (0, 0, invalidos);

        var idsLista = pares.Select(p => p.IdLista).ToList();
        var idsInsumo = pares.Select(p => p.IdInsumo).Distinct().ToList();

        var listas = await _db.ProveedoresInsumosListas.AsNoTracking()
            .Where(l => idsLista.Contains(l.Id))
            .Select(l => new { l.Id, l.IdProveedor }).ToDictionaryAsync(l => l.Id);
        var insumosOk = (await _db.Insumos.AsNoTracking()
            .Where(i => idsInsumo.Contains(i.Id)).Select(i => i.Id).ToListAsync()).ToHashSet();
        var existentes = (await _db.InsumosProveedores.AsNoTracking()
            .Where(ip => idsLista.Contains(ip.IdListaProveedor))
            .Select(ip => new { ip.IdListaProveedor, ip.IdInsumo }).ToListAsync())
            .Select(x => (x.IdListaProveedor, x.IdInsumo)).ToHashSet();

        var vinculados = 0; var ya = 0;
        foreach (var p in pares)
        {
            if (!listas.TryGetValue(p.IdLista, out var lista) || !insumosOk.Contains(p.IdInsumo)) { invalidos++; continue; }
            if (existentes.Contains((p.IdLista, p.IdInsumo))) { ya++; continue; }
            _db.InsumosProveedores.Add(new InsumosProveedor
            {
                IdInsumo = p.IdInsumo,
                IdProveedor = lista.IdProveedor,
                IdListaProveedor = p.IdLista
            });
            vinculados++;
        }
        if (vinculados > 0) await _db.SaveChangesAsync();
        return (vinculados, ya, invalidos);
    }
}
