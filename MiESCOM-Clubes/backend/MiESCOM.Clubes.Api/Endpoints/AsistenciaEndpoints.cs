using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

/// <summary>
/// Pase de lista. Las sesiones salen del horario: el responsable solo marca a los presentes y, al
/// guardar, los demás quedan con falta. Tiene hasta el domingo; después la lista se cierra con falta
/// para todos (ver CierreDeListas) y solo la administración puede corregirla.
/// </summary>
public static class AsistenciaEndpoints
{
    public static void MapAsistenciaEndpoints(this IEndpointRouteBuilder app)
    {
        var gestion = app.MapGroup("/api/gestion").RequireAuthorization(AuthClaims.GestionPolicy);

        gestion.MapGet("/sesiones", ListarSesiones);
        gestion.MapGet("/sesiones/{horarioId:int}/{fecha}", ConsultarLista);
        gestion.MapPut("/sesiones/{horarioId:int}/{fecha}", GuardarLista);
        gestion.MapGet("/integrantes", ListarIntegrantes);
    }

    /// <summary>Sesiones del semestre hasta hoy, con y sin lista, de la más reciente a la más antigua.</summary>
    private static async Task<IResult> ListarSesiones(
        int actividadId,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        if (!user.PuedeGestionar(actividadId))
        {
            return Results.Forbid();
        }

        var periodo = await db.Periodos.AsNoTracking().ActualAsync(cancellationToken);
        if (periodo is null)
        {
            return Results.Ok(Array.Empty<SesionDto>());
        }

        var horarios = await db.Horarios
            .AsNoTracking()
            .Include(h => h.Periodo)
            .Include(h => h.Modalidad)
            .Include(h => h.Sesiones).ThenInclude(s => s.Asistencias)
            .Where(h => h.PeriodoId == periodo.Id && h.ActividadId == actividadId)
            .ToListAsync(cancellationToken);
        var integrantes = await IntegrantesAsync(db, periodo.Id, actividadId, cancellationToken);
        var sinClases = await db.DiasSinClases.AsNoTracking().ToListAsync(cancellationToken);

        var hoy = HoraEscom.Hoy();
        var sesiones = new List<SesionDto>();
        foreach (var horario in horarios)
        {
            var guardadas = horario.Sesiones.ToDictionary(s => s.Fecha);
            sesiones.AddRange(guardadas.Values.Select(s => SesionDto.De(horario, s.Fecha, s, 0, user)));

            if (!horario.Activo)
            {
                continue;
            }

            foreach (var fecha in horario.FechasHasta(hoy, sinClases).Where(f => !guardadas.ContainsKey(f)))
            {
                var esperados = integrantes.Count(i => horario.LeToca(i, fecha));
                if (esperados > 0)
                {
                    sesiones.Add(SesionDto.De(horario, fecha, null, esperados, user));
                }
            }
        }

        return Results.Ok(sesiones.OrderByDescending(s => s.Fecha).ThenByDescending(s => s.HoraInicio));
    }

    private static async Task<IResult> ConsultarLista(
        int horarioId,
        DateOnly fecha,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var (lista, error) = await AbrirListaAsync(horarioId, fecha, user, db, cancellationToken);
        return error ?? Results.Ok(lista!.ToDto(user));
    }

    private static async Task<IResult> GuardarLista(
        int horarioId,
        DateOnly fecha,
        GuardarListaRequest request,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        // Sin este dato no se guarda nada: una petición incompleta le pondría falta a todos.
        if (request.Presentes is null && !request.Suspendida)
        {
            return Respuestas.Invalido("Indica quiénes asistieron.");
        }

        var (lista, error) = await AbrirListaAsync(horarioId, fecha, user, db, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (!user.IsAdmin() && fecha < HoraEscom.LunesDe(HoraEscom.Hoy()))
        {
            return Respuestas.Conflicto(
                "El plazo para esta lista terminó el domingo de esa semana. Si hay un error, pide a la administración que la corrija.");
        }

        var presentes = request.Suspendida ? [] : request.Presentes!.ToHashSet();
        if (!presentes.IsSubsetOf(lista!.Alumnos.Select(a => a.Id)))
        {
            return Respuestas.Conflicto("La lista de integrantes cambió. Vuelve a abrirla para pasar lista.");
        }
        if (lista.Alumnos.Count == 0)
        {
            return Respuestas.Conflicto("No había integrantes aceptados en esa fecha.");
        }

        var sesion = lista.Sesion;
        if (sesion is null)
        {
            sesion = new Sesion { HorarioId = horarioId, Fecha = fecha };
            db.Sesiones.Add(sesion);
        }
        sesion.RegistradaPorId = user.CuentaGestionId();
        sesion.RegistradaEn = DateTime.UtcNow;
        sesion.Suspendida = request.Suspendida;

        if (request.Suspendida)
        {
            sesion.Asistencias.Clear();
        }
        foreach (var alumno in request.Suspendida ? [] : lista.Alumnos)
        {
            var asistencia = sesion.Asistencias.FirstOrDefault(a => a.InscripcionId == alumno.Id);
            if (asistencia is null)
            {
                asistencia = new Asistencia { InscripcionId = alumno.Id };
                sesion.Asistencias.Add(asistencia);
            }
            asistencia.Presente = presentes.Contains(alumno.Id);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ClubesDbContext.EsDuplicado(ex))
        {
            return Respuestas.Conflicto("Alguien más acaba de pasar esta lista. Vuelve a abrirla para revisarla.");
        }

        return Results.Ok(SesionDto.De(lista.Horario, fecha, sesion, lista.Alumnos.Count, user));
    }

    /// <summary>Integrantes aceptados este semestre, con sus asistencias y faltas.</summary>
    private static async Task<IResult> ListarIntegrantes(
        int actividadId,
        ClaimsPrincipal user,
        ClubesDbContext db,
        AsistenciaSettings settings,
        CancellationToken cancellationToken)
    {
        if (!user.PuedeGestionar(actividadId))
        {
            return Results.Forbid();
        }

        var periodo = await db.Periodos.AsNoTracking().ActualAsync(cancellationToken);
        if (periodo is null)
        {
            return Results.Ok(new IntegrantesResponse(settings.FaltasParaBaja, []));
        }

        var integrantes = await db.Inscripciones
            .AsNoTracking()
            .Include(i => i.Modalidad)
            .Include(i => i.Asistencias).ThenInclude(a => a.Sesion).ThenInclude(s => s.Horario)
            .Where(i => i.PeriodoId == periodo.Id
                && i.ActividadId == actividadId
                && i.Estado == Inscripcion.EstadoAceptado)
            .OrderBy(i => i.NombreAlumno)
            .ToListAsync(cancellationToken);

        var boletas = integrantes.Select(i => i.Boleta).ToList();
        var estatus = await db.Alumnos
            .Where(a => boletas.Contains(a.Boleta))
            .ToDictionaryAsync(a => a.Boleta, a => a.Estatus, cancellationToken);

        return Results.Ok(new IntegrantesResponse(
            settings.FaltasParaBaja,
            integrantes.Select(i => new IntegranteDto(
                i.Id,
                i.Boleta,
                i.NombreAlumno,
                i.Modalidad?.Nombre,
                estatus.TryGetValue(i.Boleta, out var inscrito) ? inscrito : null,
                ResumenAsistencia.De(i.Asistencias)))));
    }

    // ---------- Quién debe estar en cada lista ----------

    private static Task<List<Inscripcion>> IntegrantesAsync(
        ClubesDbContext db,
        int periodoId,
        int actividadId,
        CancellationToken cancellationToken) =>
        db.Inscripciones
            .Where(i => i.PeriodoId == periodoId
                && i.ActividadId == actividadId
                && i.Estado == Inscripcion.EstadoAceptado)
            .ToListAsync(cancellationToken);

    private static async Task<(ListaAbierta? Lista, IResult? Error)> AbrirListaAsync(
        int horarioId,
        DateOnly fecha,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var horario = await db.Horarios
            .Include(h => h.Periodo)
            .Include(h => h.Modalidad)
            .FirstOrDefaultAsync(h => h.Id == horarioId, cancellationToken);
        if (horario is null)
        {
            return (null, Respuestas.NoExiste("Ese horario ya no existe."));
        }
        if (!user.PuedeGestionar(horario.ActividadId))
        {
            return (null, Results.Forbid());
        }

        var hoy = HoraEscom.Hoy();
        if (horario.Periodo.Fin < hoy)
        {
            return (null, Respuestas.Conflicto("El semestre ya terminó; sus listas no se pueden cambiar."));
        }
        if (fecha > hoy)
        {
            return (null, Respuestas.Invalido("Todavía no se puede pasar lista de una sesión futura."));
        }

        var sesion = await db.Sesiones
            .Include(s => s.Asistencias).ThenInclude(a => a.Inscripcion)
            .FirstOrDefaultAsync(s => s.HorarioId == horarioId && s.Fecha == fecha, cancellationToken);
        if (sesion is null)
        {
            var sinClases = await db.DiasSinClases.AsNoTracking().ToListAsync(cancellationToken);
            if (!horario.Activo || !horario.TocaEl(fecha, sinClases))
            {
                return (null, Respuestas.NoExiste("No hay sesión en esa fecha según el horario."));
            }
        }

        // Quien ya estaba en la lista sigue en ella aunque después haya dejado la actividad.
        var alumnos = (await IntegrantesAsync(db, horario.PeriodoId, horario.ActividadId, cancellationToken))
            .Where(i => horario.LeToca(i, fecha))
            .Concat(sesion?.Asistencias.Select(a => a.Inscripcion) ?? [])
            .DistinctBy(i => i.Id)
            .OrderBy(i => i.NombreAlumno, StringComparer.InvariantCultureIgnoreCase)
            .ToList();

        return (new ListaAbierta(horario, fecha, sesion, alumnos), null);
    }

    private sealed record ListaAbierta(Horario Horario, DateOnly Fecha, Sesion? Sesion, List<Inscripcion> Alumnos)
    {
        public ListaDto ToDto(ClaimsPrincipal user) => new(
            SesionDto.De(Horario, Fecha, Sesion, Alumnos.Count, user),
            Alumnos.Select(a => new AlumnoListaDto(
                a.Id,
                a.Boleta,
                a.NombreAlumno,
                Sesion?.Asistencias.FirstOrDefault(x => x.InscripcionId == a.Id)?.Presente ?? false)));
    }

    /// <param name="Presentes">Id de inscripción de quienes asistieron; los demás quedan con falta.</param>
    /// <param name="Suspendida">No hubo sesión: no se registran asistencias ni faltas.</param>
    public sealed record GuardarListaRequest(int[]? Presentes, bool Suspendida = false);

    /// <param name="Integrantes">Cuántos están en la lista de ese día.</param>
    /// <param name="Presentes">Null si todavía no se pasa lista o si no hubo sesión.</param>
    /// <param name="Estado">PENDIENTE, GUARDADA, SUSPENDIDA o AUTOMATICA (nadie la guardó a tiempo).</param>
    /// <param name="Limite">Domingo de esa semana: último día del responsable para guardarla o corregirla.</param>
    /// <param name="PuedeEditar">Si la cuenta todavía puede guardarla o corregirla.</param>
    public sealed record SesionDto(
        int HorarioId,
        DateOnly Fecha,
        TimeOnly HoraInicio,
        TimeOnly HoraFin,
        string Lugar,
        string? ModalidadNombre,
        int Integrantes,
        int? Presentes,
        string Estado,
        DateOnly Limite,
        bool PuedeEditar)
    {
        /// <param name="sesion">Con sus asistencias; null si todavía no se guarda.</param>
        /// <param name="esperados">Cuántos irían en la lista si todavía no se guarda.</param>
        public static SesionDto De(Horario h, DateOnly fecha, Sesion? sesion, int esperados, ClaimsPrincipal user)
        {
            var limite = HoraEscom.LunesDe(fecha).AddDays(6);
            return new SesionDto(
                h.Id,
                fecha,
                h.HoraInicio,
                h.HoraFin,
                h.Lugar,
                h.Modalidad?.Nombre,
                sesion is null || sesion.Suspendida ? esperados : sesion.Asistencias.Count,
                sesion is null || sesion.Suspendida ? null : sesion.Asistencias.Count(a => a.Presente),
                sesion switch
                {
                    null => "PENDIENTE",
                    { Suspendida: true } => "SUSPENDIDA",
                    { RegistradaPorId: null } => "AUTOMATICA",
                    _ => "GUARDADA",
                },
                limite,
                PuedeEditar: user.IsAdmin() || HoraEscom.Hoy() <= limite);
        }
    }

    public sealed record ListaDto(SesionDto Sesion, IEnumerable<AlumnoListaDto> Alumnos);

    public sealed record AlumnoListaDto(int InscripcionId, string Boleta, string NombreAlumno, bool Presente);

    /// <param name="FaltasParaBaja">Faltas seguidas a partir de las cuales se puede dar de baja.</param>
    public sealed record IntegrantesResponse(int FaltasParaBaja, IEnumerable<IntegranteDto> Integrantes);

    /// <param name="Inscrito">Si está inscrito en el semestre; null si todavía no se consulta a MiESCOM.</param>
    public sealed record IntegranteDto(
        int InscripcionId,
        string Boleta,
        string NombreAlumno,
        string? ModalidadNombre,
        bool? Inscrito,
        ResumenAsistencia Resumen);
}
