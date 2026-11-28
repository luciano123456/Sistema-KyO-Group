namespace SistemaKyoGroup.Models.Common
{
    public class EliminacionMasivaFallo
    {
        public int Id { get; set; }
        public string Etiqueta { get; set; } = "";
        public string Motivo { get; set; } = "";
    }

    /// <summary>Resultado de una eliminaciÃ³n masiva: cuÃ¡ntos se borraron y cuÃ¡les no (con el motivo).</summary>
    public class EliminacionMasivaResult
    {
        public int Eliminados { get; set; }
        public List<EliminacionMasivaFallo> Fallidos { get; set; } = new();
        /// <summary>Ids no eliminados solo porque tienen líneas de compras (se pueden borrar en cascada).</summary>
        public List<int> BloqueadosPorCompras { get; set; } = new();
        public int LineasCompraBloqueantes { get; set; }
    }

    public class AjusteMasivoFallo
    {
        public int Id { get; set; }
        public string Etiqueta { get; set; } = "";
        public string Motivo { get; set; } = "";
    }

    public class AjusteMasivoResult
    {
        public int Actualizados { get; set; }
        public int SinCambio { get; set; }
        public List<AjusteMasivoFallo> Fallidos { get; set; } = new();
    }
}

