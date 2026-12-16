using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;
using MiESCOM.Clubes.Api.Integracion;

namespace MiESCOM.Clubes.Api.Endpoints;

public static class InscripcionesAlumnoEndpoints
{
    public static void MapInscripcionesAlumnoEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/inscripciones").RequireAuthorization(AuthClaims.AlumnoPolicy);

        grupo.MapGet("/mias", ListarMias);
        grupo.MapPost("/", SolicitarInscripcion);
        grupo.MapPost("/{id:int}/cancelar", CancelarSolicitud);
    }

    private static async Task<IResult> ListarMias(
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var boleta = user.Boleta();
        var hoy = HoraEscom.Hoy();

        var items = await db.Inscripciones
            .AsNoTracking()
            .Where(i => i.Boleta == boleta && i.Estado != Inscripcion.EstadoCancelada && i.Periodo.Fin >= hoy)
            .Include(i => i.Periodo)
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .Include(i => i.Asistencias).ThenInclude(a => a.Sesion).ThenInclude(s => s.Horario)
            .OrderByDescending(i => i.SolicitadaEn)
            .ToListAsync(cancellationToken);

        return Results.Ok(items.Select(ToDto));
    }

    private static async Task<IResult> SolicitarInscripcion(
        SolicitarInscripcionRequest request,
        ClaimsPrincipal user,
        ClubesDbContext db,
        MiEscomClient miEscom,
        CancellationToken cancellationToken)
    {
        if (request.ActividadId is null && string.IsNullOrWhiteSpace(request.ActividadSlug))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "Indica la actividad.");
        }

        var actividad = await db.Actividades
            .Include(a => a.Modalidades)
            .FirstOrDefaultAsync(
                a => a.Activa && (
                    (request.ActividadId.HasValue && a.Id == request.ActividadId.Value) ||
                    (!string.IsNullOrWhiteSpace(request.ActividadSlug) && a.Slug == request.ActividadSlug)),
                cancellationToken);

        if (actividad is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: "La actividad no existe.");
        }

        int? modalidadId = null;
        ActividadModalidad? modalidad = null;
        if (actividad.Modalidades.Count > 0)
        {
            modalidad = actividad.Modalidades.FirstOrDefault(m =>
                (request.ModalidadId.HasValue && m.Id == request.ModalidadId.Value) ||
                (!string.IsNullOrWhiteSpace(request.ModalidadSlug) && m.Slug == request.ModalidadSlug));

            if (modalidad is null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    detail: $"Selecciona una modalidad válida para {actividad.Nombre}.");
            }
            modalidadId = modalidad.Id;
        }
        else if (request.ModalidadId.HasValue || !string.IsNullOrWhiteSpace(request.ModalidadSlug))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"{actividad.Nombre} no tiene modalidades.");
        }

        var periodo = await db.Periodos.ConSolicitudesAbiertasAsync(cancellationToken);
        if (periodo is null)
        {
            return Respuestas.Conflicto("Por ahora no se reciben solicitudes.");
        }

        var boleta = user.Boleta();

        var dadoDeBaja = await db.Inscripciones.AnyAsync(
            i => i.Boleta == boleta
                && i.PeriodoId == periodo.Id
                && i.ActividadId == actividad.Id
                && i.Estado == Inscripcion.EstadoBajaPorFaltas,
            cancellationToken);
        if (dadoDeBaja)
        {
            return Respuestas.Conflicto(
                $"Te dieron de baja de {actividad.Nombre} por faltas. Podrás volver a solicitar el próximo semestre.");
        }

        var yaExiste = await db.Inscripciones.AnyAsync(
            i => i.Boleta == boleta
                && i.PeriodoId == periodo.Id
                && i.ActividadId == actividad.Id
                && i.ModalidadId == modalidadId
                && i.Estado != Inscripcion.EstadoCancelada
                && i.Estado != Inscripcion.EstadoNoSePresento,
            cancellationToken);

        if (yaExiste)
        {
            return YaSolicitada();
        }

        var respuesta = await miEscom.ObtenerAlumnoAsync(boleta, cancellationToken);
        var nombreAlumno = !string.IsNullOrWhiteSpace(respuesta.Alumno?.NombreCompleto)
            ? respuesta.Alumno.NombreCompleto
            : !string.IsNullOrWhiteSpace(user.DisplayNameOrEmpty())
                ? user.DisplayNameOrEmpty()
                : $"Alumno {boleta}";

        var inscripcion = new Inscripcion
        {
            Periodo = periodo,
            Actividad = actividad,
            Modalidad = modalidad,
            Boleta = boleta,
            NombreAlumno = nombreAlumno,
            Estado = Inscripcion.EstadoPendiente,
            SolicitadaEn = DateTime.UtcNow,
        };

        db.Inscripciones.Add(inscripcion);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ClubesDbContext.EsDuplicado(ex))
        {
            // Dos solicitudes iguales al mismo tiempo (por ejemplo, doble clic).
            return YaSolicitada();
        }

        // No estar inscrito no impide solicitar: gestión lo ve marcado.
        if (respuesta.Respondio)
        {
            await Alumno.GuardarEstatusAsync(db, boleta, respuesta.Alumno?.Periodo, cancellationToken);
        }

        return Results.Created($"/api/inscripciones/{inscripcion.Id}", ToDto(inscripcion));
    }

    private static IResult YaSolicitada() =>
        Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            detail: "Ya tienes una solicitud activa para esta actividad.");

    private static async Task<IResult> CancelarSolicitud(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var boleta = user.Boleta();

        var inscripcion = await db.Inscripciones.FirstOrDefaultAsync(
            i => i.Id == id && i.Boleta == boleta,
            cancellationToken);

        if (inscripcion is null)
        {
            return Results.NotFound();
        }

        if (inscripcion.Estado == Inscripcion.EstadoAceptado)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: "Tu inscripción ya fue aceptada; solicita tu baja directamente con la administración.");
        }

        // Ya no está en pie: la canceló antes o se cerró.
        if (inscripcion.Estado is Inscripcion.EstadoCancelada
            or Inscripcion.EstadoNoSePresento
            or Inscripcion.EstadoBajaPorFaltas)
        {
            return Results.NoContent();
        }

        inscripcion.Estado = Inscripcion.EstadoCancelada;
        inscripcion.CanceladaEn = DateTime.UtcNow;
        if (!await db.GuardarSiNoCambioAsync(cancellationToken))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: "Tu solicitud acaba de cambiar y no se canceló. Revisa su estado.");
        }

        return Results.NoContent();
    }

    private static InscripcionAlumnoDto ToDto(Inscripcion i) => new(
        i.Id,
        i.Periodo.Clave,
        i.ActividadId,
        i.Actividad.Slug,
        i.Actividad.Nombre,
        i.ModalidadId,
        i.Modalidad?.Slug,
        i.Modalidad?.Nombre,
        i.Estado,
        i.SolicitadaEn,
        i.CitaFechaHora,
        i.CitaLugar,
        i.CitaMensaje,
        i.AceptadaEn,
        i.Estado is Inscripcion.EstadoAceptado or Inscripcion.EstadoBajaPorFaltas
            ? ResumenAsistencia.De(i.Asistencias)
            : null);

    public sealed record SolicitarInscripcionRequest(
        int? ActividadId,
        string? ActividadSlug,
        int? ModalidadId,
        string? ModalidadSlug);

    public sealed record InscripcionAlumnoDto(
        int Id,
        string Periodo,
        int ActividadId,
        string ActividadSlug,
        string ActividadNombre,
        int? ModalidadId,
        string? ModalidadSlug,
        string? ModalidadNombre,
        string Estado,
        DateTime SolicitadaEn,
        DateTime? CitaFechaHora,
        string? CitaLugar,
        string? CitaMensaje,
        DateTime? AceptadaEn,
        ResumenAsistencia? Asistencia);
}
