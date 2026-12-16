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
        gestion.MapPost("/inscripciones/{id:int}/baja", DarDeBaja);
        gestion.MapPost("/inscripciones/{id:int}/reincorporar", Reincorporar)
            .RequireAuthorization(AuthClaims.AdminPolicy);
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
    /// Devuelve solo boleta, nombre, si está inscrito y el estado de la solicitud (privacidad RNF-01:
    /// nunca expone correo, teléfono ni CURP).
    /// </summary>
    private static async Task<IResult> ListarInscripciones(
        int? actividadId,
        string? estado,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CitasSettings citas,
        CancellationToken cancellationToken)
    {
        var hoy = HoraEscom.Hoy();
        var query = db.Inscripciones
            .AsNoTracking()
            .Where(i => i.Estado != Inscripcion.EstadoCancelada && i.Periodo.Fin >= hoy);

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
            if (!Inscripcion.EstadosDeGestion.Contains(filtro))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    detail: $"El estado debe ser uno de estos: {string.Join(", ", Inscripcion.EstadosDeGestion)}.");
            }
            query = query.Where(i => i.Estado == filtro);
        }

        var items = await query
            .Include(i => i.Periodo)
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .OrderByDescending(i => i.SolicitadaEn)
            .ToListAsync(cancellationToken);

        var boletas = items.Select(i => i.Boleta).Distinct().ToList();
        var estatus = await db.Alumnos
            .Where(a => boletas.Contains(a.Boleta))
            .ToDictionaryAsync(a => a.Boleta, a => a.Estatus, cancellationToken);

        return Results.Ok(items.Select(i => ToDto(i, citas, estatus.TryGetValue(i.Boleta, out var e) ? e : null)));
    }

    private static async Task<IResult> CitarEntrevista(
        int id,
        CitarEntrevistaRequest request,
        ClaimsPrincipal user,
        ClubesDbContext db,
        MiEscomClient miEscom,
        IEmailSender emailSender,
        EmailSettings email,
        CitasSettings citas,
        ILogger<CitarEntrevistaRequest> logger,
        CancellationToken cancellationToken)
    {
        if (ErrorEnCita(request) is { } error)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: error);
        }

        var (inscripcion, sinAcceso) = await BuscarAsync(id, user, db, cancellationToken);
        if (inscripcion is null)
        {
            return sinAcceso!;
        }

        // Si no se presentó, se le puede dar otra cita.
        if (inscripcion.Estado == Inscripcion.EstadoAceptado)
        {
            return Respuestas.Conflicto("El alumno ya fue aceptado.");
        }
        if (PorQueNoSePuede(inscripcion) is { } cerrada)
        {
            return cerrada;
        }

        var fechaHora = request.FechaHora!.Value.ToUniversalTime();
        var lugar = request.Lugar!.Trim();
        var mensaje = request.Mensaje?.Trim() ?? "";

        inscripcion.Estado = Inscripcion.EstadoCitado;
        inscripcion.CitaFechaHora = fechaHora;
        inscripcion.CitaLugar = lugar;
        inscripcion.CitaMensaje = mensaje;
        inscripcion.CerradaEn = null;

        // El correo se envía solo si la cita quedó guardada.
        if (await GuardarAsync(db, cancellationToken) is { } noGuardada)
        {
            return noGuardada;
        }

        var actividadEtiqueta = inscripcion.Modalidad is null
            ? inscripcion.Actividad.Nombre
            : $"{inscripcion.Actividad.Nombre} ({inscripcion.Modalidad.Nombre})";

        var correoEnviado = false;
        var alumno = (await miEscom.ObtenerAlumnoAsync(inscripcion.Boleta, cancellationToken)).Alumno;
        if (!string.IsNullOrWhiteSpace(alumno?.Correo))
        {
            try
            {
                await emailSender.SendAsync(
                    CorreoCita.Crear(
                        alumno.Correo,
                        inscripcion.NombreAlumno,
                        actividadEtiqueta,
                        fechaHora,
                        lugar,
                        mensaje,
                        email.LoginUrl),
                    cancellationToken);
                correoEnviado = true;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // La cita ya quedó guardada: gestión ve que falta avisar y el alumno la ve en la página.
                logger.LogWarning(ex, "No se pudo enviar el correo de la cita {Id}.", inscripcion.Id);
            }
        }

        return Results.Ok(new CitarEntrevistaResponse(
            ToDto(inscripcion, citas, await EstatusDeAsync(inscripcion.Boleta, db, cancellationToken)),
            correoEnviado));
    }

    /// <summary>Devuelve qué corregir en los datos de la cita, o null si están bien.</summary>
    private static string? ErrorEnCita(CitarEntrevistaRequest request)
    {
        if (request.FechaHora is not { } fechaHora)
        {
            return "Indica la fecha y hora de la entrevista.";
        }
        if (fechaHora.Kind == DateTimeKind.Unspecified)
        {
            // Sin zona horaria no se sabe si es hora de México o UTC: serían 6 horas de diferencia.
            return "La fecha y hora debe indicar su zona horaria, por ejemplo 2027-01-12T13:00:00-06:00.";
        }

        var ahora = DateTime.UtcNow;
        if (fechaHora.ToUniversalTime() <= ahora)
        {
            return "La entrevista debe ser en una fecha y hora que no haya pasado.";
        }
        if (fechaHora.ToUniversalTime() > ahora.AddYears(1))
        {
            return "La entrevista quedaría a más de un año. Revisa la fecha.";
        }
        if (string.IsNullOrWhiteSpace(request.Lugar))
        {
            return "Indica el lugar de la entrevista.";
        }
        if (request.Lugar.Trim().Length > Inscripcion.CitaLugarMaxLength)
        {
            return $"El lugar admite máximo {Inscripcion.CitaLugarMaxLength} caracteres.";
        }
        if (request.Mensaje?.Trim().Length > Inscripcion.CitaMensajeMaxLength)
        {
            return $"El mensaje admite máximo {Inscripcion.CitaMensajeMaxLength} caracteres.";
        }
        return null;
    }

    /// <summary>Busca la solicitud; si no existe, es de otra actividad o de un semestre anterior, dice por qué.</summary>
    private static async Task<(Inscripcion? Inscripcion, IResult? Error)> BuscarAsync(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var inscripcion = await db.Inscripciones
            .Include(i => i.Periodo)
            .Include(i => i.Actividad)
            .Include(i => i.Modalidad)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (inscripcion is null)
        {
            return (null, Results.NotFound());
        }
        if (!user.PuedeGestionar(inscripcion.ActividadId))
        {
            return (null, Results.Forbid());
        }
        if (inscripcion.Periodo.Fin < HoraEscom.Hoy())
        {
            return (null, Respuestas.Conflicto("El semestre de esta solicitud ya terminó."));
        }
        return (inscripcion, null);
    }

    /// <summary>Devuelve por qué no se pudo guardar, o null si se guardó.</summary>
    private static async Task<IResult?> GuardarAsync(ClubesDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            return await db.GuardarSiNoCambioAsync(cancellationToken)
                ? null
                : Respuestas.Conflicto("La solicitud cambió mientras la revisabas y no se guardó la acción. Revisa su estado.");
        }
        catch (DbUpdateException ex) when (ClubesDbContext.EsDuplicado(ex))
        {
            // Al reabrir una solicitud cerrada cuando el alumno ya envió otra.
            return Respuestas.Conflicto("El alumno ya envió otra solicitud para esta actividad. Revisa esa.");
        }
    }

    private static async Task<IResult> AceptarInscripcion(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CitasSettings citas,
        CancellationToken cancellationToken)
    {
        var (inscripcion, sinAcceso) = await BuscarAsync(id, user, db, cancellationToken);
        if (inscripcion is null)
        {
            return sinAcceso!;
        }

        if (PorQueNoSePuede(inscripcion) is { } cerrada)
        {
            return cerrada;
        }

        if (inscripcion.Estado != Inscripcion.EstadoAceptado)
        {
            if (!inscripcion.PuedeAceptarse)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    detail: "Primero cita al alumno a entrevista; después podrás aceptarlo.");
            }

            inscripcion.Estado = Inscripcion.EstadoAceptado;
            inscripcion.AceptadaEn = DateTime.UtcNow;
            inscripcion.CerradaEn = null;
            if (await GuardarAsync(db, cancellationToken) is { } noGuardada)
            {
                return noGuardada;
            }
        }

        return Results.Ok(ToDto(inscripcion, citas, await EstatusDeAsync(inscripcion.Boleta, db, cancellationToken)));
    }

    /// <summary>Confirma la baja de quien llegó al límite de faltas seguidas.</summary>
    private static async Task<IResult> DarDeBaja(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CitasSettings citas,
        AsistenciaSettings asistencia,
        CancellationToken cancellationToken)
    {
        var (inscripcion, sinAcceso) = await BuscarAsync(id, user, db, cancellationToken);
        if (inscripcion is null)
        {
            return sinAcceso!;
        }
        if (inscripcion.Estado != Inscripcion.EstadoAceptado)
        {
            return Respuestas.Conflicto("El alumno ya no está en la actividad.");
        }

        await db.Entry(inscripcion)
            .Collection(i => i.Asistencias)
            .Query()
            .Include(a => a.Sesion).ThenInclude(s => s.Horario)
            .LoadAsync(cancellationToken);
        var seguidas = ResumenAsistencia.De(inscripcion.Asistencias).FaltasSeguidas;
        if (seguidas < asistencia.FaltasParaBaja)
        {
            return Respuestas.Conflicto(
                $"Solo se puede dar de baja con {asistencia.FaltasParaBaja} faltas seguidas; tiene {seguidas}.");
        }

        inscripcion.Estado = Inscripcion.EstadoBajaPorFaltas;
        inscripcion.CerradaEn = DateTime.UtcNow;
        return await GuardarAsync(db, cancellationToken)
            ?? Results.Ok(ToDto(inscripcion, citas, await EstatusDeAsync(inscripcion.Boleta, db, cancellationToken)));
    }

    /// <summary>La administración deshace una baja por faltas. El alumno conserva sus asistencias.</summary>
    private static async Task<IResult> Reincorporar(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CitasSettings citas,
        CancellationToken cancellationToken)
    {
        var (inscripcion, sinAcceso) = await BuscarAsync(id, user, db, cancellationToken);
        if (inscripcion is null)
        {
            return sinAcceso!;
        }
        if (inscripcion.Estado != Inscripcion.EstadoBajaPorFaltas)
        {
            return Respuestas.Conflicto("El alumno no está dado de baja.");
        }

        inscripcion.Estado = Inscripcion.EstadoAceptado;
        inscripcion.CerradaEn = null;
        return await GuardarAsync(db, cancellationToken)
            ?? Results.Ok(ToDto(inscripcion, citas, await EstatusDeAsync(inscripcion.Boleta, db, cancellationToken)));
    }

    /// <summary>Por qué ya no se puede citar ni aceptar esta solicitud, o null si sigue abierta.</summary>
    private static IResult? PorQueNoSePuede(Inscripcion i) => i.Estado switch
    {
        Inscripcion.EstadoCancelada => Respuestas.Conflicto("El alumno canceló esta solicitud."),
        Inscripcion.EstadoBajaPorFaltas => Respuestas.Conflicto(
            "El alumno fue dado de baja por faltas. Solo la administración puede reincorporarlo."),
        _ => null,
    };

    private static Task<bool?> EstatusDeAsync(string boleta, ClubesDbContext db, CancellationToken cancellationToken) =>
        db.Alumnos.Where(a => a.Boleta == boleta).Select(a => (bool?)a.Estatus).FirstOrDefaultAsync(cancellationToken);

    private static GestionInscripcionDto ToDto(Inscripcion i, CitasSettings citas, bool? inscrito) => new(
        i.Id,
        i.Periodo.Clave,
        i.ActividadId,
        i.Actividad.Slug,
        i.Actividad.Nombre,
        i.ModalidadId,
        i.Modalidad?.Nombre,
        i.Boleta,
        i.NombreAlumno,
        inscrito,
        i.Estado,
        i.SolicitadaEn,
        i.CitaFechaHora,
        i.CitaLugar,
        i.CitaMensaje,
        i.AceptadaEn,
        i.PuedeAceptarse,
        i.Estado == Inscripcion.EstadoCitado ? i.CitaFechaHora?.AddDays(citas.DiasParaAceptar) : null);

    public sealed record ActividadResumenDto(int Id, string Slug, string Nombre, string Categoria, string Tipo);

    public sealed record CitarEntrevistaRequest(DateTime? FechaHora, string? Lugar, string? Mensaje);

    public sealed record CitarEntrevistaResponse(GestionInscripcionDto Inscripcion, bool CorreoEnviado);

    /// <param name="Inscrito">Si está inscrito en el semestre; null si todavía no se consulta a MiESCOM.</param>
    public sealed record GestionInscripcionDto(
        int Id,
        string Periodo,
        int ActividadId,
        string ActividadSlug,
        string ActividadNombre,
        int? ModalidadId,
        string? ModalidadNombre,
        string Boleta,
        string NombreAlumno,
        bool? Inscrito,
        string Estado,
        DateTime SolicitadaEn,
        DateTime? CitaFechaHora,
        string? CitaLugar,
        string? CitaMensaje,
        DateTime? AceptadaEn,
        bool PuedeAceptar,
        DateTime? AceptarAntesDe);
}
