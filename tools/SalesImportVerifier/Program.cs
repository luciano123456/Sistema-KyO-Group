using SistemaKyoGroup.Application.Helpers;

if (args.Length != 3)
{
    Console.Error.WriteLine("Uso: SalesImportVerifier <ranking.xlsx> <consolidado.xlsm> <transaccional.xlsx>");
    return 2;
}

using var rankingStream = File.OpenRead(args[0]);
var ranking = RankingVentasExcelParser.Parse(rankingStream, Path.GetFileName(args[0]));
using var consolidatedStream = File.OpenRead(args[1]);
var consolidated = VentasExcelParser.Parse(consolidatedStream, Path.GetFileName(args[1])).Consolidado
    ?? throw new InvalidDataException("Se esperaba formato consolidado.");
using var transactionalStream = File.OpenRead(args[2]);
var transactional = VentasExcelParser.Parse(transactionalStream, Path.GetFileName(args[2])).Transaccional
    ?? throw new InvalidDataException("Se esperaba formato transaccional.");

Console.WriteLine($"Ranking: lineas={ranking.CantidadLineas}; total={ranking.TotalCalculado:0.####}; incidencias={ranking.Incidencias.Count}; hash={ranking.HashSHA256}");
Console.WriteLine($"Consolidado: snapshots={consolidated.CantidadSnapshots}; ajustes={consolidated.CantidadAjustes}; incidencias={consolidated.Incidencias.Count}; hash={consolidated.HashSHA256}");
Console.WriteLine($"Transaccional: operaciones={transactional.CantidadOperaciones}; pagos={transactional.CantidadPagos}; total={transactional.TotalCalculado:0.####}; incidencias={transactional.Incidencias.Count}; hash={transactional.HashSHA256}");

var failures = new List<string>();
if (ranking.Error is not null) failures.Add($"Ranking error: {ranking.Error}");
if (ranking.CantidadLineas != 542) failures.Add($"Ranking esperado 542, obtenido {ranking.CantidadLineas}.");
if (ranking.TotalCalculado != 92_867_469m) failures.Add($"Ranking total esperado 92867469, obtenido {ranking.TotalCalculado}.");
if (consolidated.CantidadSnapshots != 1089) failures.Add($"Snapshots esperados 1089, obtenidos {consolidated.CantidadSnapshots}.");
if (consolidated.CantidadAjustes != 1404) failures.Add($"Ajustes esperados 1404, obtenidos {consolidated.CantidadAjustes}.");
if (transactional.CantidadOperaciones != 1990) failures.Add($"Operaciones esperadas 1990, obtenidas {transactional.CantidadOperaciones}.");

foreach (var failure in failures) Console.Error.WriteLine(failure);
return failures.Count == 0 ? 0 : 1;
