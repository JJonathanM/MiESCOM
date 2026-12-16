using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

/// <summary>Horario semanal de cada actividad. Lo registran sus responsables.</summary>
public static class HorariosEndpoints
{
    private static readonly string[] Dias = ["lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo"];

    public static void MapHorariosEndpoints(this IEndpointRouteBuilder app)
    {
        var horarios = app.MapGroup("/api/gestion/horarios").RequireAuthorization(AuthClaims.GestionPolicy);

        horarios.MapGet("/", Listar);
        horarios.MapPost("/", Agregar);
        horarios.MapDelete("/{id:int}", Quitar);
    }

    private static async Task<IResult> Listar(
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
        var horarios = periodo is null
            ? []
            : await db.Horarios
                .AsNoTracking()
                .Include(h => h.Modalidad)
                .Where(h => h.Activo && h.PeriodoId == periodo.Id && h.ActividadId == actividadId)
                .OrderBy(h => h.DiaSemana).ThenBy(h => h.HoraInicio)
                .ToListAsync(cancellationToken);

        return Results.Ok(new HorariosResponse(periodo?.Clave, horarios.Select(HorarioDto.De)));
    }

    /// <summary>Agrega el mismo horario en uno o varios días de la semana.</summary>
    private static async Task<IResult> Agregar(
        HorarioRequest request,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        if (!user.PuedeGestionar(request.ActividadId))
        {
            return Results.Forbid();
        }

        var dias = (request.Dias ?? []).Distinct().Order().ToArray();
        var lugar = request.Lugar?.Trim() ?? "";
        if (dias.Length == 0 || dias.Any(d => d is < 1 or > 7))
        {
            return Respuestas.Invalido("Elige al menos un día.");
        }
        if (request is not { HoraInicio: { } inicio, HoraFin: { } fin })
        {
            return Respuestas.Invalido("Indica a qué hora empieza y a qué hora termina.");
        }
        if (inicio >= fin)
        {
            return Respuestas.Invalido("La hora de término debe ser después de la de inicio.");
        }
        if (lugar.Length is 0 or > Horario.LugarMaxLength)
        {
            return Respuestas.Invalido($"Indica el lugar (máximo {Horario.LugarMaxLength} caracteres).");
        }

        var actividad = await db.Actividades
            .Include(a => a.Modalidades)
            .FirstOrDefaultAsync(a => a.Id == request.ActividadId && a.Activa, cancellationToken);
        if (actividad is null)
        {
            return Respuestas.NoExiste("La actividad no existe.");
        }
        if (request.ModalidadId is int modalidadId && actividad.Modalidades.All(m => m.Id != modalidadId))
        {
            return Respuestas.Invalido($"Esa modalidad no es de {actividad.Nombre}.");
        }

        var periodo = await db.Periodos.ActualAsync(cancellationToken);
        if (periodo is null)
        {
            return Respuestas.Conflicto("La administración todavía no registra el semestre.");
        }

        // Dos horarios que se cruzan serían dos listas, y dos faltas, por la misma sesión.
        var cruce = await db.Horarios
            .Where(h => h.Activo && h.PeriodoId == periodo.Id && h.ActividadId == actividad.Id
                && dias.Contains(h.DiaSemana)
                && h.HoraInicio < fin && h.HoraFin > inicio
                && (h.ModalidadId == null || request.ModalidadId == null || h.ModalidadId == request.ModalidadId))
            .FirstOrDefaultAsync(cancellationToken);
        if (cruce is not null)
        {
            return Respuestas.Conflicto(
                $"Se cruza con el horario del {Dias[cruce.DiaSemana - 1]} de {cruce.HoraInicio:HH\\:mm} a {cruce.HoraFin:HH\\:mm}.");
        }

        var hoy = HoraEscom.Hoy();
        db.Horarios.AddRange(dias.Select(dia => new Horario
        {
            PeriodoId = periodo.Id,
            ActividadId = actividad.Id,
            ModalidadId = request.ModalidadId,
            DiaSemana = dia,
            HoraInicio = inicio,
            HoraFin = fin,
            Lugar = lugar,
            VigenteDesde = hoy > periodo.Inicio ? hoy : periodo.Inicio,
        }));
        await db.SaveChangesAsync(cancellationToken);

        return await Listar(actividad.Id, user, db, cancellationToken);
    }

    /// <summary>Lo borra si nunca se pasó lista; si no, deja de aplicar y las listas se conservan.</summary>
    private static async Task<IResult> Quitar(
        int id,
        ClaimsPrincipal user,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var horario = await db.Horarios.FirstOrDefaultAsync(h => h.Id == id && h.Activo, cancellationToken);
        if (horario is null)
        {
            return Respuestas.NoExiste("Ese horario ya no existe.");
        }
        if (!user.PuedeGestionar(horario.ActividadId))
        {
            return Results.Forbid();
        }

        if (await db.Sesiones.AnyAsync(s => s.HorarioId == id, cancellationToken))
        {
            horario.Activo = false;
        }
        else
        {
            db.Horarios.Remove(horario);
        }
        await db.SaveChangesAsync(cancellationToken);

        return Results.NoContent();
    }

    /// <param name="Dias">1 = lunes … 7 = domingo.</param>
    public sealed record HorarioRequest(
        int ActividadId,
        int? ModalidadId,
        int[]? Dias,
        TimeOnly? HoraInicio,
        TimeOnly? HoraFin,
        string? Lugar);

    public sealed record HorariosResponse(string? Periodo, IEnumerable<HorarioDto> Horarios);
}

/// <param name="Dia">1 = lunes … 7 = domingo.</param>
public sealed record HorarioDto(
    int Id,
    int? ModalidadId,
    string? ModalidadNombre,
    int Dia,
    TimeOnly HoraInicio,
    TimeOnly HoraFin,
    string Lugar)
{
    public static HorarioDto De(Horario h) =>
        new(h.Id, h.ModalidadId, h.Modalidad?.Nombre, h.DiaSemana, h.HoraInicio, h.HoraFin, h.Lugar);
}
