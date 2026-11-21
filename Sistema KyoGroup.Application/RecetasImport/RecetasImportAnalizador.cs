using System.Globalization;

namespace SistemaKyoGroup.Application.RecetasImport;

/// <summary>
/// Interpreta lo leído del Excel contra lo que ya hay en el sistema: qué se crea, qué se actualiza y qué tiene errores.
///
/// Subrecetas dentro de subrecetas: el ORDEN de las filas del Excel no importa. Todas las subrecetas de la hoja se
/// conocen de entrada, se evalúan en orden de dependencia (las de abajo primero) y se avisa si hay ciclos. Una subreceta
/// puede llevar otra que todavía no existe en el sistema siempre que esté en la hoja: se guardan las dos en la misma
/// transacción (ver <see cref="RecetasImportService"/>).
/// </summary>
public static class RecetasImportAnalizador
{
    public static ImpPlan Analizar(ImpLectura lectura, ImpCatalogos catalogos, ImpOpciones opciones)
        => new Motor(lectura, catalogos, opciones).Ejecutar();

    // Largos máximos de las columnas.
    private const int MaxSku = 150;
    private const int MaxNombreSub = 150;
    private const int MaxNombreReceta = 255;
    private const int MaxCategoria = 150;

    private static readonly string[][] GruposUnidad =
    {
        new[] { "unidad", "unidades", "und", "unid", "un", "u", "unds" },
        new[] { "porcion", "porciones", "porc" },
        new[] { "kg", "kgs", "kilo", "kilos", "kilogramo", "kilogramos" },
        new[] { "lts", "lt", "l", "litro", "litros" },
        new[] { "grs", "gr", "g", "gramos", "gramo" },
        new[] { "ml", "cc", "cm3", "mililitros" },
    };

    private sealed class Linea
    {
        public int Fila { get; set; }
        /// <summary>'I' insumo, 'S' subreceta.</summary>
        public char Tipo { get; set; }
        public int Id { get; set; }
        /// <summary>Subreceta de esta misma importación (todavía sin Id, o existente que se actualiza).</summary>
        public string? KeySub { get; set; }
        public string Sku { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Unidad { get; set; } = "";
        public decimal Cantidad { get; set; }
        public decimal Costo { get; set; }
        public bool DeTanda { get; set; }
        public bool Descartada { get; set; }
        public decimal CostoUnitario { get; set; }
        public decimal Subtotal { get; set; }
        public VMImportacionLinea Vm { get; set; } = null!;
        public string ClaveDestino => Tipo == 'I' ? "I:" + Id : (KeySub != null ? "W:" + KeySub : "S:" + Id);
    }

    private sealed class Nodo
    {
        public string Key { get; set; } = "";
        public ImpCabecera Cab { get; set; } = null!;
        public List<ImpLineaLeida> Lineas { get; set; } = new();
        public List<string> Errores { get; set; } = new();
        public List<string> Advertencias { get; set; } = new();
        public bool EnCiclo { get; set; }
        public bool Evaluado { get; set; }
        public bool Bloqueado { get; set; }
        public bool Omitida { get; set; }
        public ImpExistente? Existente { get; set; }
        public int IdUnidadMedida { get; set; }
        public string UnidadNombre { get; set; } = "";
        public decimal Rinde { get; set; }
        public decimal CostoInsumos { get; set; }
        public decimal CostoSubs { get; set; }
        public decimal CostoPorcion { get; set; }
        public decimal CostoUnitario { get; set; }
        public int SinPrecio { get; set; }
        public List<Linea> Finales { get; set; } = new();
        public List<VMImportacionLinea> LineasVm { get; set; } = new();
        public HashSet<string> HijasTanda { get; set; } = new(StringComparer.Ordinal);
        public string Estado { get; set; } = "";
        public bool Valido => Errores.Count == 0 && !Bloqueado;
    }

    private sealed class Motor
    {
        private readonly ImpLectura _lec;
        private readonly ImpCatalogos _cat;
        private readonly ImpOpciones _op;
        private readonly bool _esSub;

        private readonly Dictionary<string, ImpInsumo> _insumos = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ImpExistente> _subsSistema = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ImpExistente> _existentes = new(StringComparer.Ordinal);
        private readonly HashSet<string> _existentesRepetidos = new(StringComparer.Ordinal);

        private readonly Dictionary<string, Nodo> _nodos = new(StringComparer.Ordinal);
        private readonly List<Nodo> _ordenEvaluacion = new();

        public Motor(ImpLectura lec, ImpCatalogos cat, ImpOpciones op)
        {
            _lec = lec;
            _cat = cat;
            _op = op;
            _esSub = op.EsSubrecetas;
        }

        public ImpPlan Ejecutar()
        {
            var plan = new ImpPlan();
            var vm = plan.Preview;
            vm.Ok = true;
            vm.Tipo = _esSub ? "subrecetas" : "recetas";
            vm.Archivo = _lec.Archivo;
            vm.HojaCabecera = _lec.HojaCabecera;
            vm.HojaComposicion = _lec.HojaComposicion;
            vm.Avisos.AddRange(_lec.Avisos);

            IndexarSistema();
            CrearNodos(vm);
            AsignarLineas(vm);
            ValidarCabeceras();
            if (_esSub) DetectarCiclos();

            foreach (var n in _nodos.Values.OrderBy(x => x.Cab.Fila)) Evaluar(n);

            DefinirEstados();
            ArmarPlan(plan);
            ArmarFilas(vm);
            CalcularTotales(vm);
            return plan;
        }

        // ------------------------------------------------------------------
        // Lo que hay en el sistema
        // ------------------------------------------------------------------

        private void IndexarSistema()
        {
            foreach (var i in _cat.Insumos.OrderBy(x => x.Id))
            {
                var k = ImpTexto.KeySku(i.Sku);
                if (k.Length > 0 && !_insumos.ContainsKey(k)) _insumos[k] = i;
            }

            foreach (var s in _cat.Subrecetas.OrderBy(x => x.Id))
            {
                var k = ImpTexto.KeySku(s.Sku);
                if (k.Length > 0 && !_subsSistema.ContainsKey(k)) _subsSistema[k] = s;
            }

            foreach (var e in (_esSub ? _cat.Subrecetas : _cat.Recetas).OrderBy(x => x.Id))
            {
                var k = ImpTexto.KeySku(e.Sku);
                if (k.Length == 0) continue;
                if (_existentes.ContainsKey(k)) _existentesRepetidos.Add(k);
                else _existentes[k] = e;
            }
        }

        private ImpUnidad? ResolverUnidad(string? texto)
        {
            var k = ImpTexto.Clave(texto);
            if (k.Length == 0) return null;
            var grupo = GruposUnidad.FirstOrDefault(g => g.Contains(k));
            foreach (var c in grupo ?? new[] { k })
            {
                var u = _cat.Unidades.Where(x => ImpTexto.Clave(x.Nombre) == c).OrderBy(x => x.Id).FirstOrDefault();
                if (u != null) return u;
            }

            return null;
        }

        // ------------------------------------------------------------------
        // Nodos: una subreceta (o receta) por SKU de la hoja
        // ------------------------------------------------------------------

        private void CrearNodos(VMImportacionRecetas vm)
        {
            var repetidas = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (var cab in _lec.Cabeceras.OrderBy(c => c.Fila))
            {
                var key = ImpTexto.KeySku(cab.Sku);
                if (key.Length == 0)
                {
                    vm.Filas.Add(new VMImportacionFila
                    {
                        Clave = "fila-" + cab.Fila,
                        FilaExcel = cab.Fila,
                        Nombre = cab.Nombre,
                        Unidad = cab.Unidad,
                        Rinde = cab.Rinde ?? 0,
                        Estado = "error",
                        Errores = { "Falta el SKU. Sin SKU no se puede importar ni usar en otras composiciones." },
                    });
                    continue;
                }

                if (_nodos.ContainsKey(key))
                {
                    if (!repetidas.TryGetValue(key, out var filas)) repetidas[key] = filas = new List<int> { _nodos[key].Cab.Fila };
                    filas.Add(cab.Fila);
                    continue;
                }

                _nodos[key] = new Nodo { Key = key, Cab = cab };
            }

            foreach (var (key, filas) in repetidas)
                _nodos[key].Errores.Add($"El SKU está repetido en la hoja {_lec.HojaCabecera} (filas {string.Join(", ", filas)}). Dejá una sola fila por SKU.");
        }

        private void AsignarLineas(VMImportacionRecetas vm)
        {
            var huerfanas = new List<int>();
            var sinPadre = new List<int>();
            foreach (var ln in _lec.Lineas.OrderBy(l => l.Fila))
            {
                var key = ImpTexto.KeySku(ln.SkuPadre);
                if (key.Length == 0) sinPadre.Add(ln.Fila);
                else if (_nodos.TryGetValue(key, out var n)) n.Lineas.Add(ln);
                else huerfanas.Add(ln.Fila);
            }

            if (huerfanas.Count > 0)
                vm.Avisos.Add($"{huerfanas.Count} línea(s) de {_lec.HojaComposicion} tienen un SKU que no figura en la hoja {_lec.HojaCabecera} y se ignoran (filas {ListarFilas(huerfanas)}).");
            if (sinPadre.Count > 0)
                vm.Avisos.Add($"{sinPadre.Count} línea(s) de {_lec.HojaComposicion} no tienen SKU del padre y se ignoran (filas {ListarFilas(sinPadre)}).");
        }

        private static string ListarFilas(List<int> filas)
            => string.Join(", ", filas.Take(10)) + (filas.Count > 10 ? $" y {filas.Count - 10} más" : "");

        private void ValidarCabeceras()
        {
            var maxNombre = _esSub ? MaxNombreSub : MaxNombreReceta;
            foreach (var n in _nodos.Values)
            {
                var c = n.Cab;
                if (c.Sku.Length > MaxSku) n.Errores.Add($"El SKU es demasiado largo (máximo {MaxSku} caracteres).");
                if (c.Nombre.Length == 0) n.Errores.Add("Falta el nombre.");
                else if (c.Nombre.Length > maxNombre) n.Errores.Add($"El nombre es demasiado largo (máximo {maxNombre} caracteres).");

                if (c.Rinde == null)
                    n.Errores.Add(c.RindeTexto.Length == 0 ? "Falta el rinde." : $"El rinde «{c.RindeTexto}» no es un número.");
                else if (Math.Round(c.Rinde.Value, 2) <= 0)
                    n.Errores.Add("El rinde tiene que ser al menos 0,01.");
                else
                    n.Rinde = Math.Round(c.Rinde.Value, 2);

                if (c.Unidad.Length == 0)
                {
                    n.Errores.Add("Falta la unidad.");
                }
                else
                {
                    var u = ResolverUnidad(c.Unidad);
                    if (u == null) n.Errores.Add($"La unidad «{c.Unidad}» no existe en el sistema. Cargala en Unidades de medida o usá una existente.");
                    else { n.IdUnidadMedida = u.Id; n.UnidadNombre = u.Nombre; }
                }

                if (_existentes.TryGetValue(n.Key, out var e))
                {
                    n.Existente = e;
                    if (_existentesRepetidos.Contains(n.Key))
                        n.Advertencias.Add($"Hay más de un registro con este SKU en el sistema: se usa el de menor Id ({e.Id}).");
                    if (!_op.ActualizarExistentes) n.Omitida = true;
                }
            }
        }

        // ------------------------------------------------------------------
        // Ciclos (solo subrecetas): A lleva B y B lleva A, directa o indirectamente,
        // incluso a través de subrecetas que ya están en el sistema.
        // ------------------------------------------------------------------

        private void DetectarCiclos()
        {
            string KeySistema(ImpExistente s) => ImpTexto.KeySku(s.Sku) is { Length: > 0 } k ? k : "#" + s.Id;
            var keyPorId = _cat.Subrecetas.ToDictionary(s => s.Id, KeySistema);
            var adj = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            foreach (var n in _nodos.Values.Where(x => !x.Omitida))
            {
                var hijos = new List<string>();
                foreach (var ln in n.Lineas.Where(l => l.Tipo == "S"))
                {
                    var ck = ImpTexto.KeySku(ln.SkuComponente);
                    if (ck.Length == 0 || ck == n.Key) continue;
                    if ((_nodos.TryGetValue(ck, out var h) && !h.Omitida) || _subsSistema.ContainsKey(ck)) hijos.Add(ck);
                }

                adj[n.Key] = hijos;
            }

            foreach (var s in _cat.Subrecetas)
            {
                var k = KeySistema(s);
                if (adj.ContainsKey(k)) continue;
                adj[k] = s.Lineas.Where(x => x.Tipo == 'S' && x.IdDestino != s.Id)
                    .Select(x => keyPorId.TryGetValue(x.IdDestino, out var hk) ? hk : null)
                    .Where(x => x != null).Select(x => x!).ToList();
            }

            foreach (var comp in ComponentesConexas(adj).Where(c => c.Count > 1))
            {
                var nombres = comp.OrderBy(x => x, StringComparer.Ordinal).ToList();
                var texto = $"Referencia circular: estas subrecetas se usan unas a otras ({string.Join(", ", nombres.Take(8))}{(nombres.Count > 8 ? "…" : "")}).";
                foreach (var k in comp)
                {
                    if (_nodos.TryGetValue(k, out var n) && !n.Omitida)
                    {
                        n.EnCiclo = true;
                        n.Errores.Add(texto);
                    }
                }
            }
        }

        /// <summary>Tarjan: componentes fuertemente conexas de un grafo dirigido.</summary>
        private static List<List<string>> ComponentesConexas(Dictionary<string, List<string>> adj)
        {
            var resultado = new List<List<string>>();
            var indice = new Dictionary<string, int>(StringComparer.Ordinal);
            var bajo = new Dictionary<string, int>(StringComparer.Ordinal);
            var enPila = new HashSet<string>(StringComparer.Ordinal);
            var pila = new Stack<string>();
            var contador = 0;

            void Visitar(string v)
            {
                indice[v] = bajo[v] = contador++;
                pila.Push(v);
                enPila.Add(v);

                if (adj.TryGetValue(v, out var hijos))
                {
                    foreach (var w in hijos)
                    {
                        if (!indice.ContainsKey(w))
                        {
                            Visitar(w);
                            bajo[v] = Math.Min(bajo[v], bajo[w]);
                        }
                        else if (enPila.Contains(w))
                        {
                            bajo[v] = Math.Min(bajo[v], indice[w]);
                        }
                    }
                }

                if (bajo[v] != indice[v]) return;
                var comp = new List<string>();
                string x;
                do
                {
                    x = pila.Pop();
                    enPila.Remove(x);
                    comp.Add(x);
                } while (x != v);

                resultado.Add(comp);
            }

            foreach (var v in adj.Keys.ToList())
                if (!indice.ContainsKey(v)) Visitar(v);

            return resultado;
        }

        // ------------------------------------------------------------------
        // Evaluación: resolver ingredientes y costear. Las subrecetas que lleva se evalúan primero.
        // ------------------------------------------------------------------

        private void Evaluar(Nodo n)
        {
            if (n.Evaluado) return;
            n.Evaluado = true;

            // No se toca: se usa lo que ya está en el sistema.
            if (n.Omitida)
            {
                _ordenEvaluacion.Add(n);
                return;
            }

            if (n.Lineas.Count == 0)
                n.Errores.Add($"No tiene ingredientes en la hoja {_lec.HojaComposicion}.");

            var resueltas = new List<Linea>();
            foreach (var ln in n.Lineas.OrderBy(l => l.Fila))
            {
                var vl = new VMImportacionLinea { Fila = ln.Fila, Sku = ln.SkuComponente, Cantidad = ln.Cantidad ?? 0 };
                n.LineasVm.Add(vl);

                string? error = null;
                if (ln.Tipo.Length == 0)
                    error = ln.TipoTexto.Length == 0
                        ? "Falta el tipo de componente (Insumo o Subreceta)."
                        : $"El tipo de componente «{ln.TipoTexto}» no es válido (usá Insumo o Subreceta).";
                else if (ln.SkuComponente.Length == 0)
                    error = "Falta el SKU del componente.";
                else if (ln.Cantidad == null || ln.Cantidad <= 0)
                    error = ln.CantidadTexto.Length == 0
                        ? "Falta la cantidad."
                        : $"La cantidad «{ln.CantidadTexto}» no es válida (tiene que ser un número mayor a 0).";

                if (ln.Tipo.Length > 0) vl.Tipo = ln.Tipo == "I" ? "insumo" : "subreceta";
                if (error != null)
                {
                    FallaLinea(n, vl, error);
                    continue;
                }

                var linea = ln.Tipo == "I" ? ResolverInsumo(n, ln, vl) : ResolverSubreceta(n, ln, vl);
                if (linea == null) continue;

                linea.Fila = ln.Fila;
                linea.Vm = vl;
                linea.Cantidad = ln.Cantidad!.Value;
                resueltas.Add(linea);
            }

            // Mismo ingrediente repetido: se suman.
            foreach (var g in resueltas.GroupBy(l => l.ClaveDestino).Where(g => g.Count() > 1))
            {
                var primera = g.First();
                primera.Cantidad = g.Sum(x => x.Cantidad);
                primera.Vm.Aviso = Unir(primera.Vm.Aviso, $"Se sumaron {g.Count()} líneas del mismo ingrediente");
                foreach (var otra in g.Skip(1))
                {
                    otra.Descartada = true;
                    otra.Vm.Aviso = $"Sumada a la fila {primera.Fila}";
                }
            }

            foreach (var l in resueltas.Where(x => !x.Descartada))
            {
                if (l.Tipo == 'S' && _esSub)
                {
                    // SubRecetas_SubRecetas.Cantidad guarda 2 decimales.
                    var redondeada = Math.Round(l.Cantidad, 2, MidpointRounding.AwayFromZero);
                    if (redondeada <= 0)
                    {
                        FallaLinea(n, l.Vm, "La cantidad es menor a 0,01 y una subreceta dentro de otra subreceta se guarda con 2 decimales.");
                        continue;
                    }

                    if (redondeada != l.Cantidad)
                        l.Vm.Aviso = Unir(l.Vm.Aviso, $"La cantidad se redondea a {redondeada.ToString("0.##", CultureInfo.InvariantCulture)} (una subreceta dentro de otra guarda 2 decimales)");
                    l.Cantidad = redondeada;
                }
                else
                {
                    l.Cantidad = Math.Round(l.Cantidad, 6);
                }

                l.CostoUnitario = Math.Round(l.Costo, 2);
                l.Subtotal = Math.Round(l.Cantidad * l.Costo, 2);
                l.Vm.Cantidad = l.Cantidad;
                l.Vm.Costo = l.CostoUnitario;
                l.Vm.Subtotal = l.Subtotal;
                n.Finales.Add(l);
                if (l.Tipo == 'I') n.CostoInsumos += l.Subtotal; else n.CostoSubs += l.Subtotal;
                if (l.Tipo == 'S' && l.KeySub != null) n.HijasTanda.Add(l.KeySub);
            }

            n.CostoPorcion = n.CostoInsumos + n.CostoSubs;
            n.CostoUnitario = n.Rinde > 0 ? Math.Round(n.CostoPorcion / n.Rinde, 2) : 0;

            if (n.SinPrecio > 0)
                n.Advertencias.Add($"{n.SinPrecio} insumo(s) sin precio cargado: el costo queda incompleto hasta que tengan precio.");
            if (n.Existente != null && n.Cab.Nombre.Length > 0
                && !string.Equals(n.Existente.Nombre?.Trim(), n.Cab.Nombre, StringComparison.Ordinal))
                n.Advertencias.Add($"El nombre cambia de «{n.Existente.Nombre}» a «{n.Cab.Nombre}».");

            _ordenEvaluacion.Add(n);
        }

        private static void FallaLinea(Nodo n, VMImportacionLinea vl, string error)
        {
            vl.Error = error;
            n.Errores.Add($"Fila {vl.Fila}: {error}");
        }

        private Linea? ResolverInsumo(Nodo n, ImpLineaLeida ln, VMImportacionLinea vl)
        {
            if (!_insumos.TryGetValue(ImpTexto.KeySku(ln.SkuComponente), out var ins))
            {
                FallaLinea(n, vl, $"El insumo con SKU «{ln.SkuComponente}» no existe en el sistema.");
                return null;
            }

            vl.Nombre = ins.Nombre;
            vl.Unidad = ins.Unidad;
            vl.Origen = "sistema";
            if (ins.Costo <= 0)
            {
                vl.Aviso = "Sin precio cargado: costo 0";
                n.SinPrecio++;
            }

            return new Linea { Tipo = 'I', Id = ins.Id, Sku = ins.Sku, Nombre = ins.Nombre, Unidad = ins.Unidad, Costo = ins.Costo };
        }

        private Linea? ResolverSubreceta(Nodo n, ImpLineaLeida ln, VMImportacionLinea vl)
        {
            var ck = ImpTexto.KeySku(ln.SkuComponente);
            if (_esSub && ck == n.Key)
            {
                FallaLinea(n, vl, "Una subreceta no puede contenerse a sí misma.");
                return null;
            }

            // 1) Subreceta de esta misma hoja (esté donde esté: antes, después o todavía sin crear).
            if (_esSub && _nodos.TryGetValue(ck, out var hijo) && !hijo.Omitida)
            {
                vl.Nombre = hijo.Cab.Nombre;
                vl.Unidad = hijo.UnidadNombre.Length > 0 ? hijo.UnidadNombre : hijo.Cab.Unidad;
                vl.Origen = "tanda";

                if (hijo.EnCiclo)
                {
                    if (!n.EnCiclo)
                    {
                        n.Bloqueado = true;
                        vl.Error = $"«{hijo.Cab.Sku}» tiene una referencia circular y no se puede importar.";
                    }

                    return null;
                }

                Evaluar(hijo);
                if (!hijo.Valido)
                {
                    n.Bloqueado = true;
                    vl.Error = $"«{hijo.Cab.Sku}» tiene errores y no se puede importar: corregila primero.";
                    return null;
                }

                return new Linea
                {
                    Tipo = 'S',
                    Id = hijo.Existente?.Id ?? 0,
                    KeySub = hijo.Key,
                    Sku = hijo.Cab.Sku,
                    Nombre = hijo.Cab.Nombre,
                    Unidad = hijo.UnidadNombre,
                    Costo = hijo.CostoUnitario,
                    DeTanda = true,
                };
            }

            // 2) Subreceta que ya está en el sistema.
            if (_subsSistema.TryGetValue(ck, out var ss))
            {
                vl.Nombre = ss.Nombre;
                vl.Unidad = ss.Unidad;
                vl.Origen = "sistema";
                return new Linea { Tipo = 'S', Id = ss.Id, Sku = ss.Sku, Nombre = ss.Nombre, Unidad = ss.Unidad, Costo = ss.CostoUnitario };
            }

            // 3) No está en ningún lado.
            if (!_esSub && _lec.SkusSubrecetasHoja.Contains(ck))
                FallaLinea(n, vl, $"La subreceta «{ln.SkuComponente}» está en la hoja SUBRECETAS pero todavía no existe en el sistema: importá primero las subrecetas desde la pantalla Subrecetas.");
            else if (_esSub)
                FallaLinea(n, vl, $"La subreceta «{ln.SkuComponente}» no está en la hoja SUBRECETAS ni en el sistema.");
            else
                FallaLinea(n, vl, $"La subreceta «{ln.SkuComponente}» no existe en el sistema. Las subrecetas se importan desde la pantalla Subrecetas.");
            return null;
        }

        private static string? Unir(string? a, string b) => string.IsNullOrEmpty(a) ? b : a + ". " + b;

        // ------------------------------------------------------------------
        // Estados y plan
        // ------------------------------------------------------------------

        private void DefinirEstados()
        {
            foreach (var n in _nodos.Values)
            {
                if (n.Omitida) n.Estado = "omitida";
                else if (n.Errores.Count > 0) n.Estado = "error";
                else if (n.Bloqueado) n.Estado = "bloqueada";
                else if (n.Existente == null) n.Estado = "alta";
                else n.Estado = SonIguales(n) ? "sinCambios" : "actualizacion";
            }
        }

        private bool SonIguales(Nodo n)
        {
            var e = n.Existente!;
            if (n.Rinde != Math.Round(e.Rinde ?? 0, 2)) return false;
            if (e.IdUnidadMedida != n.IdUnidadMedida) return false;
            if (!string.Equals(e.Nombre?.Trim(), n.Cab.Nombre, StringComparison.Ordinal)) return false;
            if (Math.Round(e.CostoUnitario, 2) != Math.Round(n.CostoUnitario, 2)) return false;

            var nuevas = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var l in n.Finales)
            {
                string k;
                if (l.Tipo == 'I') k = "I:" + l.Id;
                else if (l.KeySub != null)
                {
                    // Usa una subreceta de esta importación: solo es igual si esa subreceta ya existe en el sistema.
                    var hija = _nodos[l.KeySub].Existente;
                    if (hija == null) return false;
                    k = "S:" + hija.Id;
                }
                else k = "S:" + l.Id;
                nuevas[k] = nuevas.GetValueOrDefault(k) + l.Cantidad;
            }

            var viejas = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var x in e.Lineas)
            {
                var k = (x.Tipo == 'I' ? "I:" : "S:") + x.IdDestino;
                viejas[k] = viejas.GetValueOrDefault(k) + x.Cantidad;
            }

            if (nuevas.Count != viejas.Count) return false;
            foreach (var (k, v) in nuevas)
                if (!viejas.TryGetValue(k, out var otro) || Math.Round(otro, 4) != Math.Round(v, 4)) return false;
            return true;
        }

        private void ArmarPlan(ImpPlan plan)
        {
            // Las subrecetas que otras usan van primero (orden en que terminó la evaluación).
            foreach (var n in _ordenEvaluacion.Where(x => x.Estado is "alta" or "actualizacion"))
            {
                var up = new ImpUnidadPlan
                {
                    Key = n.Key,
                    Sku = n.Cab.Sku,
                    Nombre = n.Cab.Nombre,
                    IdExistente = n.Existente?.Id,
                    IdUnidadMedida = n.IdUnidadMedida,
                    Categoria = LimitarTexto(n.Cab.Categoria ?? "Sin categoría", MaxCategoria),
                    Rendimiento = n.Rinde,
                    CostoInsumos = n.CostoInsumos,
                    CostoSubrecetas = n.CostoSubs,
                    CostoPorcion = n.CostoPorcion,
                    CostoUnitario = n.CostoUnitario,
                    Estado = n.Estado,
                };

                foreach (var l in n.Finales)
                {
                    up.Lineas.Add(new ImpLineaPlan
                    {
                        Tipo = l.Tipo,
                        IdDestino = l.Id,
                        KeySub = l.KeySub,
                        Cantidad = l.Cantidad,
                        CostoUnitario = l.CostoUnitario,
                        Subtotal = l.Subtotal,
                    });
                }

                plan.Unidades.Add(up);
            }

            var existentes = new HashSet<string>(_cat.Categorias.Select(ImpTexto.Clave), StringComparer.Ordinal);
            plan.Preview.CategoriasNuevas = plan.Unidades
                .Where(u => u.IdExistente == null && !string.IsNullOrWhiteSpace(u.Categoria))
                .Select(u => u.Categoria!.Trim())
                .Where(c => !existentes.Contains(ImpTexto.Clave(c)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string LimitarTexto(string t, int max) => t.Length <= max ? t : t[..max];

        private void ArmarFilas(VMImportacionRecetas vm)
        {
            var orden = new Dictionary<string, int>(StringComparer.Ordinal);
            var i = 0;
            foreach (var n in _ordenEvaluacion.Where(x => x.Estado is "alta" or "actualizacion")) orden[n.Key] = ++i;

            foreach (var n in _nodos.Values.OrderBy(x => x.Cab.Fila))
            {
                var fila = new VMImportacionFila
                {
                    Clave = n.Key,
                    FilaExcel = n.Cab.Fila,
                    Sku = n.Cab.Sku,
                    Nombre = n.Cab.Nombre,
                    Categoria = n.Cab.Categoria,
                    Rinde = n.Cab.Rinde ?? 0,
                    Unidad = n.Cab.Unidad,
                    Estado = n.Estado,
                    IdExistente = n.Existente?.Id,
                    NombreExistente = n.Existente?.Nombre,
                    CantidadInsumos = n.Finales.Count(l => l.Tipo == 'I'),
                    CantidadSubrecetas = n.Finales.Count(l => l.Tipo == 'S'),
                    CostoPorcion = n.CostoPorcion,
                    CostoUnitario = n.CostoUnitario,
                    Orden = orden.GetValueOrDefault(n.Key),
                    Errores = n.Errores,
                    Advertencias = n.Advertencias,
                    Lineas = n.LineasVm,
                };

                foreach (var hk in n.HijasTanda.OrderBy(x => x, StringComparer.Ordinal))
                    fila.UsaDeEstaTanda.Add($"{_nodos[hk].Cab.Sku} · {_nodos[hk].Cab.Nombre}");

                if (n.Omitida)
                    fila.Advertencias.Add("Ya existe en el sistema y está configurado para no actualizarse.");
                vm.Filas.Add(fila);
            }

            vm.Filas = vm.Filas
                .OrderBy(f => PrioridadEstado(f.Estado))
                .ThenBy(f => f.FilaExcel)
                .ToList();
        }

        private static int PrioridadEstado(string estado) => estado switch
        {
            "error" => 0,
            "bloqueada" => 1,
            "alta" => 2,
            "actualizacion" => 3,
            "sinCambios" => 4,
            "omitida" => 5,
            _ => 6,
        };

        private static void CalcularTotales(VMImportacionRecetas vm)
        {
            vm.Total = vm.Filas.Count;
            vm.Altas = vm.Filas.Count(f => f.Estado == "alta");
            vm.Actualizaciones = vm.Filas.Count(f => f.Estado == "actualizacion");
            vm.SinCambios = vm.Filas.Count(f => f.Estado == "sinCambios");
            vm.Omitidas = vm.Filas.Count(f => f.Estado == "omitida");
            vm.Errores = vm.Filas.Count(f => f.Estado == "error");
            vm.Bloqueadas = vm.Filas.Count(f => f.Estado == "bloqueada");
            vm.SinPrecio = vm.Filas.Sum(f => f.Lineas.Count(l => l.Aviso != null && l.Aviso.Contains("Sin precio")));

            vm.PuedeConfirmar = vm.Altas + vm.Actualizaciones > 0;
            if (vm.PuedeConfirmar) return;

            if (vm.Errores + vm.Bloqueadas > 0)
                vm.Confirmacion = "No hay nada para importar: todas las filas tienen errores o dependen de filas con errores. Corregí el Excel y volvé a cargarlo.";
            else if (vm.SinCambios > 0)
                vm.Confirmacion = "Todo lo que trae el archivo ya está cargado y sin cambios.";
            else if (vm.Omitidas > 0)
                vm.Confirmacion = "Todo lo que trae el archivo ya existe y está configurado para no actualizarse.";
            else
                vm.Confirmacion = "No hay nada para importar.";
        }
    }
}
