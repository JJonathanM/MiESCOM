using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;
using MiESCOM.Clubes.Api.Email;
using MiESCOM.Clubes.Api.Integracion;

namespace MiESCOM.Clubes.Api.Endpoints;

public static class GestionInscripcionesEndpoints
{
    public static void MapGestionInscripcionesEndpoints(this IEndpointRouteBuilder app)
    {
        var gestion = app.MapGroup("/api/gestion").RequireAuthorization(AuthClaims.GestionPolicy);

        gestion.MapGet("/actividades", ListarActividadesGestion);
        gestion.MapGet("/inscripciones", ListarInscripciones);
        gestion.MapPost("/inscripciones/{id:int}/citar", CitarEntrevista);
        gestion.MapPost("/inscripciones/{id:int}/aceptar", AceptarInscripcion);
    }

    private static async Task<IResult> ListarActividadesGestion(
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var query = db.Actividades.AsNoTracking().Where(a => a.Activa);

        if (!user.IsAdmin())
        {
            var actividadId = user.ManagedActividadId();
            if (actividadId is null)
            {
                return Results.Forbid();
            }
            query = query.Where(a => a.Id == actividadId.Value);
        }

        var actividades = await query
            .OrderBy(a => a.Id)
            .Select(a => new ActividadResumenDto(a.Id, a.Slug, a.Nombre, a.Categoria, a.Tipo))
            .ToListAsync(cancellationToken);

        return Results.Ok(actividades);
    }

    /// <summary>
    /// Devuelve solo boleta, nombre y estado (privacidad RNF-01: nunca expone correo, teléfono ni CURP).
    /// </summary>
    private static async Task<IResult> ListarInscripciones(
        int? actividadId,
        string? estado,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var query = db.Inscripciones
            .AsNoTracking()
            .Where(i => i.Estado != Inscripcion.EstadoCancelada);

        if (user.IsAdmin())
        {
            if (actividadId.HasValue)
            {
                query = query.Where(i => i.ActividadId == actividadId.Value);
            }
        }
        else
        {
            var miActividadId = user.ManagedActividadId();
            if (miActividadId is null)
            {
                return Results.Forbid();
            }
            query = query.Where(i => i.ActividadId == miActividadId.Value);
        }

        if (!string.IsNullOrWhiteSpace(estado))
        {
            var filtro = estado.Trim().ToUpperInvariant();
            query = query.Where(i => i.Estado == filtro);
        }

        var items = await query
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .OrderByDescending(i => i.SolicitadaEn)
            .Select(i => ToDto(i))
            .ToListAsync(cancellationToken);

        return Results.Ok(items);
    }

    private static async Task<IResult> CitarEntrevista(
        int id,
        CitarEntrevistaRequest request,
        ClaimsPrincipal user,
        ClubesDbContext db,
        MiEscomClient miEscom,
        CitaEmailSender emailSender,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Lugar))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: "Indica el lugar de la entrevista.");
        }

        if (request.FechaHora == default)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: "Indica la fecha y hora de la entrevista.");
        }

        var inscripcion = await db.Inscripciones
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (inscripcion is null)
        {
            return Results.NotFound();
        }

        if (!PuedeGestionar(user, inscripcion.ActividadId))
        {
            return Results.Forbid();
        }

        if (inscripcion.Estado is not (Inscripcion.EstadoPendiente or Inscripcion.EstadoCitado))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: "Solo se puede citar a solicitudes pendientes o ya citadas.");
        }

        var lugar = request.Lugar.Trim();
        var mensaje = request.Mensaje?.Trim() ?? "";

        inscripcion.Estado = Inscripcion.EstadoCitado;
        inscripcion.CitaFechaHora = request.FechaHora;
        inscripcion.CitaLugar = lugar;
        inscripcion.CitaMensaje = mensaje;

        await db.SaveChangesAsync(cancellationToken);

        var actividadEtiqueta = inscripcion.Modalidad is null
            ? inscripcion.Actividad.Nombre
            : $"{inscripcion.Actividad.Nombre} ({inscripcion.Modalidad.Nombre})";

        var correoEnviado = false;
        var infoAlumno = await miEscom.ObtenerAlumnoAsync(inscripcion.Boleta, cancellationToken);
        if (!string.IsNullOrWhiteSpace(infoAlumno?.Correo))
        {
            correoEnviado = await emailSender.EnviarCitaAsync(
                infoAlumno.Correo,
                inscripcion.NombreAlumno,
                actividadEtiqueta,
                request.FechaHora,
                lugar,
                mensaje,
                cancellationToken);
        }

        return Results.Ok(new CitarEntrevistaResponse(ToDto(inscripcion), correoEnviado));
    }

    private static async Task<IResult> AceptarInscripcion(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var inscripcion = await db.Inscripciones
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (inscripcion is null)
        {
            return Results.NotFound();
        }

        if (!PuedeGestionar(user, inscripcion.ActividadId))
        {
            return Results.Forbid();
        }

        if (inscripcion.Estado == Inscripcion.EstadoCancelada)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: "El alumno canceló esta solicitud.");
        }

        if (inscripcion.Estado != Inscripcion.EstadoAceptado)
        {
            inscripcion.Estado = Inscripcion.EstadoAceptado;
            inscripcion.AceptadaEn = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return Results.Ok(ToDto(inscripcion));
    }

    private static bool PuedeGestionar(ClaimsPrincipal user, int actividadId) =>
        user.IsAdmin() || user.ManagedActividadId() == actividadId;

    private static GestionInscripcionDto ToDto(Inscripcion i) => new(
        i.Id,
        i.ActividadId,
        i.Actividad.Slug,
        i.Actividad.Nombre,
        i.ModalidadId,
        i.Modalidad?.Nombre,
        i.Boleta,
        i.NombreAlumno,
        i.Estado,
        i.SolicitadaEn,
        i.CitaFechaHora,
        i.CitaLugar,
        i.CitaMensaje,
        i.AceptadaEn);

    public sealed record ActividadResumenDto(int Id, string Slug, string Nombre, string Categoria, string Tipo);

    public sealed record CitarEntrevistaRequest(DateTime FechaHora, string? Lugar, string? Mensaje);

    public sealed record CitarEntrevistaResponse(GestionInscripcionDto Inscripcion, bool CorreoEnviado);

    public sealed record GestionInscripcionDto(
        int Id,
        int ActividadId,
        string ActividadSlug,
        string ActividadNombre,
        int? ModalidadId,
        string? ModalidadNombre,
        string Boleta,
        string NombreAlumno,
        string Estado,
        DateTime SolicitadaEn,
        DateTime? CitaFechaHora,
        string? CitaLugar,
        string? CitaMensaje,
        DateTime? AceptadaEn);
}
