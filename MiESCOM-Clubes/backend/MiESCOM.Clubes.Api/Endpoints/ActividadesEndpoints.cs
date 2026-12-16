using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

public static class ActividadesEndpoints
{
    public static void MapActividadesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/actividades", ListarActividades);
    }

    private static async Task<IResult> ListarActividades(ClubesDbContext db, CancellationToken cancellationToken)
    {
        var periodo = await db.Periodos.AsNoTracking().ActualAsync(cancellationToken);
        var horarios = (periodo is null
                ? []
                : await db.Horarios
                    .AsNoTracking()
                    .Include(h => h.Modalidad)
                    .Where(h => h.Activo && h.PeriodoId == periodo.Id)
                    .OrderBy(h => h.DiaSemana).ThenBy(h => h.HoraInicio)
                    .ToListAsync(cancellationToken))
            .ToLookup(h => h.ActividadId, HorarioDto.De);

        var lista = await db.Actividades
            .AsNoTracking()
            .Where(a => a.Activa)
            .Include(a => a.Modalidades)
            .OrderBy(a => a.Id)
            .ToListAsync(cancellationToken);

        return Results.Ok(lista.Select(a => new ActividadDto(
            a.Id,
            a.Slug,
            a.Nombre,
            a.Categoria,
            a.Tipo,
            a.Descripcion,
            a.Modalidades.OrderBy(m => m.Id).Select(m => new ModalidadDto(m.Id, m.Slug, m.Nombre)),
            horarios[a.Id])));
    }

    public sealed record ModalidadDto(int Id, string Slug, string Nombre);

    public sealed record ActividadDto(
        int Id,
        string Slug,
        string Nombre,
        string Categoria,
        string Tipo,
        string Descripcion,
        IEnumerable<ModalidadDto> Modalidades,
        IEnumerable<HorarioDto> Horarios);
}
