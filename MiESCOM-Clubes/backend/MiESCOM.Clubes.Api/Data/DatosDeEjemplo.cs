using Microsoft.EntityFrameworkCore;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>
/// Alumnos inventados en Fútbol y Música, con horario, listas y solicitudes, para ver en desarrollo
/// cómo se usan las pantallas de gestión (DatosDeEjemplo = true). Solo se cargan si la actividad
/// todavía no tiene solicitudes.
/// </summary>
public static class DatosDeEjemplo
{
    // MiESCOM no conoce a estos alumnos: con esta fecha, ActualizacionDeEstatus no pregunta por ellos.
    private static readonly DateTime NuncaConsultar = new(9999, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly string[] Nombres =
    [
        "Ana", "Bruno", "Carla", "Daniel", "Elena", "Fabián", "Gabriela", "Hugo", "Irene", "Javier", "Karen", "Luis",
    ];

    public static async Task CargarAsync(ClubesDbContext db)
    {
        var periodo = await db.Periodos.ActualAsync(CancellationToken.None);
        if (periodo is null)
        {
            return;
        }

        await CargarVacacionesAsync(db, periodo);
        await CargarActividadAsync(db, periodo, "futbol", "presidente.futbol@escom.example.edu", "20996500", new(14, 0), "Cancha 1");
        await CargarActividadAsync(db, periodo, "musica", "profesor.musica@escom.example.edu", "20996510", new(16, 0), "Salón de música");
    }

    /// <summary>Vacaciones de diciembre de 2026, para que sus listas no se cierren con falta para todos.</summary>
    private static async Task CargarVacacionesAsync(ClubesDbContext db, Periodo periodo)
    {
        var desde = new DateOnly(2026, 12, 19);
        var hasta = new DateOnly(2027, 1, 3);
        if (periodo.Inicio <= hasta && desde <= periodo.Fin && !await db.DiasSinClases.AnyAsync())
        {
            db.DiasSinClases.Add(new DiaSinClases { Desde = desde, Hasta = hasta, Motivo = "Vacaciones de invierno" });
            await db.SaveChangesAsync();
        }
    }

    private static async Task CargarActividadAsync(
        ClubesDbContext db,
        Periodo periodo,
        string slug,
        string correoResponsable,
        string prefijoBoleta,
        TimeOnly hora,
        string lugar)
    {
        var actividad = await db.Actividades.Include(a => a.Modalidades).FirstOrDefaultAsync(a => a.Slug == slug);
        var responsable = await db.UsuariosGestion.FirstOrDefaultAsync(u => u.Correo == correoResponsable);
        if (actividad is null || responsable is null || await db.Inscripciones.AnyAsync(i => i.ActividadId == actividad.Id))
        {
            return;
        }

        var ahora = DateTime.UtcNow;
        var lunes = HoraEscom.LunesDe(HoraEscom.Hoy());
        var inicio = lunes.AddDays(-21) > periodo.Inicio ? lunes.AddDays(-21) : periodo.Inicio;

        var solicitudes = Nombres.Select((nombre, n) => new Inscripcion
        {
            PeriodoId = periodo.Id,
            Actividad = actividad,
            Modalidad = actividad.Modalidades.ElementAtOrDefault(n % 2),
            Boleta = $"{prefijoBoleta}{n:00}",
            NombreAlumno = $"{nombre} Ejemplo",
            SolicitadaEn = ahora.AddDays(-30).AddHours(n),
        }).ToList();

        // Los últimos cuatro todavía no son integrantes: dos pendientes, uno citado y uno que no fue.
        var integrantes = solicitudes[..8];
        foreach (var integrante in integrantes)
        {
            integrante.Estado = Inscripcion.EstadoAceptado;
            integrante.AceptadaEn = ahora.AddDays(-28);
        }
        foreach (var (solicitud, dias) in new[] { (solicitudes[8], 2), (solicitudes[9], -5) })
        {
            solicitud.Estado = dias > 0 ? Inscripcion.EstadoCitado : Inscripcion.EstadoNoSePresento;
            solicitud.CitaFechaHora = ahora.AddDays(dias);
            solicitud.CitaLugar = "Edificio 1, salón 1103";
            solicitud.CitaMensaje = "";
            solicitud.CerradaEn = dias > 0 ? null : ahora.AddDays(-2);
        }
        db.Inscripciones.AddRange(solicitudes);

        db.Alumnos.AddRange(solicitudes.Select((s, n) => new Alumno
        {
            Boleta = s.Boleta,
            // Uno de los integrantes y uno de los pendientes no vienen en el Ultra del semestre.
            Estatus = n is not (2 or 10),
            UltimoPeriodo = n is not (2 or 10) ? periodo.Clave : null,
            ConsultadoEn = NuncaConsultar,
        }));

        var horarios = new[] { 1, 3, 5 }.Select(dia => new Horario
        {
            Periodo = periodo,
            Actividad = actividad,
            DiaSemana = dia,
            HoraInicio = hora,
            HoraFin = hora.AddHours(2),
            Lugar = lugar,
            VigenteDesde = inicio,
        }).ToList();
        db.Horarios.AddRange(horarios);

        // Listas de las semanas anteriores; las de esta semana quedan por pasar.
        var sinClases = await db.DiasSinClases.AsNoTracking().ToListAsync();
        var fechas = horarios
            .SelectMany(h => h.FechasHasta(lunes.AddDays(-1), sinClases).Select(fecha => (Horario: h, Fecha: fecha)))
            .OrderBy(s => s.Fecha)
            .ToList();
        foreach (var (horario, fecha) in fechas)
        {
            var restantes = fechas.Count(s => s.Fecha > fecha);
            db.Sesiones.Add(new Sesion
            {
                Horario = horario,
                Fecha = fecha,
                RegistradaPorId = responsable.Id,
                RegistradaEn = ahora,
                Asistencias = integrantes.Select((inscripcion, n) => new Asistencia
                {
                    Inscripcion = inscripcion,
                    // El quinto faltó a las últimas cinco; el sexto, a las últimas dos.
                    Presente = n switch
                    {
                        4 => restantes >= 5,
                        5 => restantes >= 2,
                        _ => (n + restantes) % 7 != 0,
                    },
                }).ToList(),
            });
        }

        await db.SaveChangesAsync();
    }
}
