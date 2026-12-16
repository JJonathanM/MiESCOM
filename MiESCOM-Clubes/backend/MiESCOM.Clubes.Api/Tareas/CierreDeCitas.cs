using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Tareas;

/// <summary>
/// Registra que el alumno no se presentó si pasó el plazo después de su entrevista y nadie lo aceptó.
/// </summary>
public static class CierreDeCitas
{
    public static Task<int> EjecutarAsync(IServiceProvider servicios, CancellationToken cancellationToken)
    {
        var db = servicios.GetRequiredService<ClubesDbContext>();
        var ahora = DateTime.UtcNow;
        var limite = ahora.AddDays(-servicios.GetRequiredService<CitasSettings>().DiasParaAceptar);

        return db.Inscripciones
            .Where(i => i.Estado == Inscripcion.EstadoCitado && i.CitaFechaHora < limite)
            .ExecuteUpdateAsync(
                cambios => cambios
                    .SetProperty(i => i.Estado, Inscripcion.EstadoNoSePresento)
                    .SetProperty(i => i.CerradaEn, ahora),
                cancellationToken);
    }
}
