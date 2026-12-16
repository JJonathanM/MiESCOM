using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Tareas;

/// <summary>
/// El responsable tiene hasta el domingo para pasar las listas de la semana. Las que no guardó se
/// cierran aquí con falta para todos.
/// </summary>
public static class CierreDeListas
{
    public static async Task<int> EjecutarAsync(IServiceProvider servicios, CancellationToken cancellationToken)
    {
        var db = servicios.GetRequiredService<ClubesDbContext>();
        var domingoAnterior = HoraEscom.LunesDe(HoraEscom.Hoy()).AddDays(-1);

        // También los semestres recién terminados: su última semana se cierra cuando ya acabaron.
        var recientes = domingoAnterior.AddDays(-30);
        var horarios = await db.Horarios
            .Include(h => h.Periodo)
            .Include(h => h.Sesiones)
            .Where(h => h.Activo && h.Periodo.Fin >= recientes)
            .ToListAsync(cancellationToken);
        var sinClases = await db.DiasSinClases.AsNoTracking().ToListAsync(cancellationToken);

        var cerradas = 0;
        foreach (var horario in horarios)
        {
            var guardadas = horario.Sesiones.Select(s => s.Fecha).ToHashSet();
            var fechas = horario.FechasHasta(domingoAnterior, sinClases).Where(f => !guardadas.Contains(f)).ToList();
            if (fechas.Count == 0)
            {
                continue;
            }

            var integrantes = await db.Inscripciones
                .AsNoTracking()
                .Where(i => i.PeriodoId == horario.PeriodoId
                    && i.ActividadId == horario.ActividadId
                    && i.Estado == Inscripcion.EstadoAceptado)
                .ToListAsync(cancellationToken);

            foreach (var fecha in fechas)
            {
                var faltas = integrantes
                    .Where(i => horario.LeToca(i, fecha))
                    .Select(i => new Asistencia { InscripcionId = i.Id })
                    .ToList();
                if (faltas.Count > 0)
                {
                    db.Sesiones.Add(new Sesion
                    {
                        HorarioId = horario.Id,
                        Fecha = fecha,
                        RegistradaEn = DateTime.UtcNow,
                        Asistencias = faltas,
                    });
                    cerradas++;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return cerradas;
    }
}
