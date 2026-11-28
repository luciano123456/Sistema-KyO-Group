namespace SistemaKyoGroup.Models;

/// <summary>Clasifica el significado del factor Rendimiento del insumo.</summary>
public enum TipoRendimientoInsumo : byte
{
    /// <summary>Sin ajuste (factor = 1).</summary>
    Ninguno = 0,
    /// <summary>Aprovechamiento / merma (tipico 0–1). Ideal = neto ÷ factor.</summary>
    Aprovechamiento = 1,
    /// <summary>Conversion de unidad u otro rendimiento de proceso. Ideal = neto ÷ factor.</summary>
    Conversion = 2
}

/// <summary>
/// Factor del insumo: Ideal a comprar = cantidad neta ÷ factor.
/// El tipo dice si es merma o conversion.
/// </summary>
public static class InsumoRendimiento
{
    public static decimal Factor(decimal? rendimiento)
    {
        if (rendimiento is null or <= 0m) return 1m;
        return rendimiento.Value;
    }

    public static decimal ACompra(decimal cantidadNeta, decimal? rendimiento)
    {
        var f = Factor(rendimiento);
        return f == 1m ? cantidadNeta : cantidadNeta / f;
    }

    public static bool EsAprovechamiento(TipoRendimientoInsumo tipo, decimal? rendimiento)
        => tipo == TipoRendimientoInsumo.Aprovechamiento && Factor(rendimiento) is > 0m and < 1m;

    public static bool EsAprovechamiento(byte tipo, decimal? rendimiento)
        => EsAprovechamiento((TipoRendimientoInsumo)tipo, rendimiento);

    public static bool EsConversion(TipoRendimientoInsumo tipo)
        => tipo == TipoRendimientoInsumo.Conversion;

    public static decimal PorcentajeMerma(TipoRendimientoInsumo tipo, decimal? rendimiento)
    {
        if (!EsAprovechamiento(tipo, rendimiento)) return 0m;
        return Math.Round((1m - Factor(rendimiento)) * 100m, 2);
    }

    public static decimal PorcentajeMerma(byte tipo, decimal? rendimiento)
        => PorcentajeMerma((TipoRendimientoInsumo)tipo, rendimiento);

    /// <summary>Inferencia al migrar valores viejos sin tipo.</summary>
    public static TipoRendimientoInsumo InferirTipo(decimal rendimiento)
    {
        var f = Factor(rendimiento);
        if (f is > 0m and < 1m) return TipoRendimientoInsumo.Aprovechamiento;
        if (f > 1m) return TipoRendimientoInsumo.Conversion;
        return TipoRendimientoInsumo.Ninguno;
    }

    public static string Etiqueta(TipoRendimientoInsumo tipo) => tipo switch
    {
        TipoRendimientoInsumo.Aprovechamiento => "Aprovechamiento",
        TipoRendimientoInsumo.Conversion => "Conversión",
        _ => "Ninguno"
    };

    public static (TipoRendimientoInsumo tipo, decimal factor) Normalizar(TipoRendimientoInsumo tipo, decimal factor)
    {
        var f = Factor(factor);
        return tipo switch
        {
            TipoRendimientoInsumo.Ninguno => (TipoRendimientoInsumo.Ninguno, 1m),
            TipoRendimientoInsumo.Aprovechamiento =>
                (TipoRendimientoInsumo.Aprovechamiento, f is > 0m and <= 1m ? f : 1m),
            TipoRendimientoInsumo.Conversion =>
                (TipoRendimientoInsumo.Conversion, f),
            _ => (TipoRendimientoInsumo.Ninguno, 1m)
        };
    }
}
