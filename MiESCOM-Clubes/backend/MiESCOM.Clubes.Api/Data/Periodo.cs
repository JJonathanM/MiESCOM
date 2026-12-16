using Microsoft.EntityFrameworkCore;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>Semestre en el que funcionan los clubes. Lo registra la administración.</summary>
public sealed class Periodo
{
    public const int ClaveLength = 5;

    public int Id { get; set; }
    /// <summary>Formato AAAAN, el mismo de MiESCOM (por ejemplo, 20271).</summary>
    public string Clave { get; set; } = "";
    public DateOnly Inicio { get; set; }
    public DateOnly Fin { get; set; }
    /// <summary>Los alumnos solo pueden solicitar entre estas dos fechas, incluidas.</summary>
    public DateOnly SolicitudesDesde { get; set; }
    public DateOnly SolicitudesHasta { get; set; }
}

public static class PeriodoConsultas
{
    /// <summary>El semestre en curso o, si no hay uno, el siguiente.</summary>
    public static Task<Periodo?> ActualAsync(this IQueryable<Periodo> periodos, CancellationToken cancellationToken)
    {
        var hoy = HoraEscom.Hoy();
        return periodos.Where(p => p.Fin >= hoy).OrderBy(p => p.Inicio).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>El semestre para el que hoy se reciben solicitudes, o null si están cerradas.</summary>
    public static Task<Periodo?> ConSolicitudesAbiertasAsync(
        this IQueryable<Periodo> periodos,
        CancellationToken cancellationToken)
    {
        var hoy = HoraEscom.Hoy();
        return periodos.FirstOrDefaultAsync(
            p => p.SolicitudesDesde <= hoy && hoy <= p.SolicitudesHasta,
            cancellationToken);
    }
}
