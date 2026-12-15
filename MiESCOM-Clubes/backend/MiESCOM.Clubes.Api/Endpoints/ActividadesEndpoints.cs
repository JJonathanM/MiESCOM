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
        var lista = await db.Actividades
            .AsNoTracking()
            .Where(a => a.Activa)
            .Include(a => a.Modalidades)
            .OrderBy(a => a.Id)
            .Select(a => new ActividadDto(
                a.Id,
                a.Slug,
                a.Nombre,
                a.Categoria,
                a.Tipo,
                a.Descripcion,
                a.Modalidades
                    .OrderBy(m => m.Id)
                    .Select(m => new ModalidadDto(m.Id, m.Slug, m.Nombre))
                    .ToList()))
            .ToListAsync(cancellationToken);

        return Results.Ok(lista);
    }

    public sealed record ModalidadDto(int Id, string Slug, string Nombre);

    public sealed record ActividadDto(
        int Id,
        string Slug,
        string Nombre,
        string Categoria,
        string Tipo,
        string Descripcion,
        List<ModalidadDto> Modalidades);
}
