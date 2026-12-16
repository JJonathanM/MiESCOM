using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

/// <summary>
/// Vacaciones y días festivos. Sin ellos, las listas de esos días se cerrarían solas con falta para todos.
/// </summary>
public static class DiasSinClasesEndpoints
{
    private const int MaxDias = 60;

    public static void MapDiasSinClasesEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/gestion/dias-sin-clases").RequireAuthorization(AuthClaims.AdminPolicy);
        admin.MapGet("/", Listar);
        admin.MapPost("/", Agregar);
        admin.MapDelete("/{id:int}", Quitar);
    }

    /// <summary>Los del semestre en curso en adelante.</summary>
    private static async Task<IResult> Listar(ClubesDbContext db, CancellationToken cancellationToken)
    {
        var desde = (await db.Periodos.AsNoTracking().ActualAsync(cancellationToken))?.Inicio ?? HoraEscom.Hoy();
        var dias = await db.DiasSinClases
            .AsNoTracking()
            .Where(d => d.Hasta >= desde)
            .OrderBy(d => d.Desde)
            .ToListAsync(cancellationToken);
        return Results.Ok(dias.Select(DiaSinClasesDto.De));
    }

    private static async Task<IResult> Agregar(
        DiaSinClasesRequest request,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        if (request.Desde is not { } desde)
        {
            return Respuestas.Invalido("Indica la fecha.");
        }
        var hasta = request.Hasta ?? desde;
        var motivo = request.Motivo?.Trim() ?? "";
        if (hasta < desde)
        {
            return Respuestas.Invalido("La última fecha no puede ser anterior a la primera.");
        }
        if (hasta > desde.AddDays(MaxDias))
        {
            return Respuestas.Invalido($"Son más de {MaxDias} días. Revisa las fechas.");
        }
        if (motivo.Length is 0 or > DiaSinClases.MotivoMaxLength)
        {
            return Respuestas.Invalido($"Indica el motivo (máximo {DiaSinClases.MotivoMaxLength} caracteres).");
        }

        var cruce = await db.DiasSinClases.AsNoTracking().FirstOrDefaultAsync(
            d => d.Desde <= hasta && desde <= d.Hasta,
            cancellationToken);
        if (cruce is not null)
        {
            return Respuestas.Conflicto($"Se cruza con «{cruce.Motivo}», que ya está registrado.");
        }

        var dia = new DiaSinClases { Desde = desde, Hasta = hasta, Motivo = motivo };
        db.DiasSinClases.Add(dia);

        // Si se registra tarde, se quitan las faltas que el sistema puso solo. Las listas que guardó
        // un responsable se conservan: ese día sí hubo sesión.
        db.Sesiones.RemoveRange(await db.Sesiones
            .Where(s => s.RegistradaPorId == null && desde <= s.Fecha && s.Fecha <= hasta)
            .ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(DiaSinClasesDto.De(dia));
    }

    private static async Task<IResult> Quitar(int id, ClubesDbContext db, CancellationToken cancellationToken)
    {
        var dia = await db.DiasSinClases.FindAsync([id], cancellationToken);
        if (dia is null)
        {
            return Respuestas.NoExiste("Ese día sin clases ya no existe.");
        }
        if (!DiaSinClasesDto.SePuedeQuitar(dia))
        {
            return Respuestas.Conflicto("Ya pasó esa semana: al quitarlo, sus sesiones quedarían con falta para todos.");
        }

        db.DiasSinClases.Remove(dia);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    /// <param name="Hasta">Si no se indica, es un solo día.</param>
    public sealed record DiaSinClasesRequest(DateOnly? Desde, DateOnly? Hasta, string? Motivo);

    public sealed record DiaSinClasesDto(int Id, DateOnly Desde, DateOnly Hasta, string Motivo, bool PuedeQuitarse)
    {
        public static DiaSinClasesDto De(DiaSinClases d) => new(d.Id, d.Desde, d.Hasta, d.Motivo, SePuedeQuitar(d));

        public static bool SePuedeQuitar(DiaSinClases d) => d.Desde >= HoraEscom.LunesDe(HoraEscom.Hoy());
    }
}
