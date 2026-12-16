using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Data;
using MiESCOM.Clubes.Api.Integracion;

namespace MiESCOM.Clubes.Api.Tareas;

/// <summary>
/// Vuelve a preguntar a MiESCOM, una vez al día, si siguen inscritos los alumnos con solicitudes o
/// actividades del semestre. Así el estatus cambia solo cuando MiESCOM recibe el Ultra.
/// </summary>
public static class ActualizacionDeEstatus
{
    private static readonly string[] Vigentes =
        [Inscripcion.EstadoPendiente, Inscripcion.EstadoCitado, Inscripcion.EstadoAceptado];

    public static async Task<int> EjecutarAsync(IServiceProvider servicios, CancellationToken cancellationToken)
    {
        var db = servicios.GetRequiredService<ClubesDbContext>();
        var miEscom = servicios.GetRequiredService<MiEscomClient>();

        var hoy = HoraEscom.Hoy();
        var limite = DateTime.UtcNow.AddDays(-1);
        var boletas = await db.Inscripciones
            .Where(i => i.Periodo.Fin >= hoy
                && Vigentes.Contains(i.Estado)
                && !db.Alumnos.Any(a => a.Boleta == i.Boleta && a.ConsultadoEn > limite))
            .Select(i => i.Boleta)
            .Distinct()
            .ToListAsync(cancellationToken);

        var actualizados = 0;
        foreach (var boleta in boletas)
        {
            var respuesta = await miEscom.ObtenerAlumnoAsync(boleta, cancellationToken);
            if (!respuesta.Respondio)
            {
                // MiESCOM no está disponible: se conserva el estatus anterior y se reintenta después.
                break;
            }
            await Alumno.GuardarEstatusAsync(db, boleta, respuesta.Alumno?.Periodo, cancellationToken);
            actualizados++;
        }
        return actualizados;
    }
}
