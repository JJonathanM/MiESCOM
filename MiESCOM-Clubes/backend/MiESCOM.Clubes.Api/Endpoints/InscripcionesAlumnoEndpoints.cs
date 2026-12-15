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

        var items = await db.Inscripciones
            .AsNoTracking()
            .Where(i => i.Boleta == boleta && i.Estado != Inscripcion.EstadoCancelada)
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .OrderByDescending(i => i.SolicitadaEn)
            .Select(i => ToDto(i))
            .ToListAsync(cancellationToken);

        return Results.Ok(items);
    }

    private static async Task<IResult> SolicitarInscripcion(
        SolicitarInscripcionRequest request,
        ClaimsPrincipal user,
        ClubesDbContext db,
        MiEscomClient miEscom,
        CancellationToken cancellationToken)
    {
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

        var boleta = user.Boleta();

        var yaExiste = await db.Inscripciones.AnyAsync(
            i => i.Boleta == boleta
                && i.ActividadId == actividad.Id
                && i.ModalidadId == modalidadId
                && i.Estado != Inscripcion.EstadoCancelada,
            cancellationToken);

        if (yaExiste)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: "Ya tienes una solicitud activa para esta actividad.");
        }

        var alumnoInfo = await miEscom.ObtenerAlumnoAsync(boleta, cancellationToken);
        var nombreAlumno = !string.IsNullOrWhiteSpace(alumnoInfo?.NombreCompleto)
            ? alumnoInfo.NombreCompleto
            : !string.IsNullOrWhiteSpace(user.DisplayNameOrEmpty())
                ? user.DisplayNameOrEmpty()
                : $"Alumno {boleta}";

        var inscripcion = new Inscripcion
        {
            ActividadId = actividad.Id,
            ModalidadId = modalidadId,
            Boleta = boleta,
            NombreAlumno = nombreAlumno,
            Estado = Inscripcion.EstadoPendiente,
            SolicitadaEn = DateTime.UtcNow,
        };

        db.Inscripciones.Add(inscripcion);
        await db.SaveChangesAsync(cancellationToken);

        inscripcion.Actividad = actividad;
        inscripcion.Modalidad = modalidad;

        return Results.Created($"/api/inscripciones/{inscripcion.Id}", ToDto(inscripcion));
    }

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

        if (inscripcion.Estado == Inscripcion.EstadoCancelada)
        {
            return Results.NoContent();
        }

        inscripcion.Estado = Inscripcion.EstadoCancelada;
        inscripcion.CanceladaEn = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return Results.NoContent();
    }

    private static InscripcionAlumnoDto ToDto(Inscripcion i) => new(
        i.Id,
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
        i.AceptadaEn);

    public sealed record SolicitarInscripcionRequest(
        int? ActividadId,
        string? ActividadSlug,
        int? ModalidadId,
        string? ModalidadSlug);

    public sealed record InscripcionAlumnoDto(
        int Id,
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
        DateTime? AceptadaEn);
}
