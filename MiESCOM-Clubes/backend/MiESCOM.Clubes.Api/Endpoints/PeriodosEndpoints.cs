using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

/// <summary>Semestres: la administración los registra y define cuándo se reciben solicitudes.</summary>
public static partial class PeriodosEndpoints
{
    public static void MapPeriodosEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/solicitudes/plazo", ConsultarPlazo);

        var admin = app.MapGroup("/api/gestion/periodos").RequireAuthorization(AuthClaims.AdminPolicy);
        admin.MapGet("/", Listar);
        admin.MapPost("/", Crear);
        admin.MapPut("/{id:int}", Actualizar);
    }

    /// <summary>Plazo abierto para solicitar o, si está cerrado, el siguiente que se conozca.</summary>
    private static async Task<IResult> ConsultarPlazo(ClubesDbContext db, CancellationToken cancellationToken)
    {
        var hoy = HoraEscom.Hoy();
        var periodo = await db.Periodos
            .AsNoTracking()
            .Where(p => p.SolicitudesHasta >= hoy)
            .OrderBy(p => p.SolicitudesDesde)
            .FirstOrDefaultAsync(cancellationToken);

        return Results.Ok(new PlazoDto(
            periodo is not null && periodo.SolicitudesDesde <= hoy,
            periodo?.Clave,
            periodo?.SolicitudesDesde,
            periodo?.SolicitudesHasta));
    }

    private static async Task<IResult> Listar(ClubesDbContext db, CancellationToken cancellationToken)
    {
        var hoy = HoraEscom.Hoy();
        var periodos = await db.Periodos.AsNoTracking().OrderByDescending(p => p.Inicio).ToListAsync(cancellationToken);
        return Results.Ok(periodos.Select(p => ToDto(p, hoy)));
    }

    private static async Task<IResult> Crear(
        PeriodoRequest request,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var periodo = new Periodo();
        db.Periodos.Add(periodo);
        return await GuardarAsync(periodo, request, db, cancellationToken);
    }

    private static async Task<IResult> Actualizar(
        int id,
        PeriodoRequest request,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var periodo = await db.Periodos.FindAsync([id], cancellationToken);
        return periodo is null
            ? Respuestas.NoExiste("El semestre no existe.")
            : await GuardarAsync(periodo, request, db, cancellationToken);
    }

    private static async Task<IResult> GuardarAsync(
        Periodo periodo,
        PeriodoRequest request,
        ClubesDbContext db,
        CancellationToken cancellationToken)
    {
        var clave = request.Clave?.Trim() ?? "";
        if (!ClaveRegex().IsMatch(clave))
        {
            return Respuestas.Invalido("La clave debe tener el formato AAAAN, por ejemplo 20271.");
        }
        if (request is not
            {
                Inicio: { } inicio,
                Fin: { } fin,
                SolicitudesDesde: { } desde,
                SolicitudesHasta: { } hasta,
            })
        {
            return Respuestas.Invalido("Indica las cuatro fechas.");
        }
        if (inicio >= fin)
        {
            return Respuestas.Invalido("El semestre debe terminar después de empezar.");
        }
        if (desde > hasta)
        {
            return Respuestas.Invalido("Las solicitudes no pueden cerrar antes de abrir.");
        }
        if (hasta > fin)
        {
            return Respuestas.Invalido("Las solicitudes deben cerrar antes de que termine el semestre.");
        }

        // Sin cruces: cada fecha debe pertenecer a un solo semestre, y cada solicitud también.
        var cruce = await db.Periodos.AsNoTracking().FirstOrDefaultAsync(
            p => p.Id != periodo.Id
                && (p.Clave == clave
                    || (p.Inicio <= fin && inicio <= p.Fin)
                    || (p.SolicitudesDesde <= hasta && desde <= p.SolicitudesHasta)),
            cancellationToken);
        if (cruce is not null)
        {
            return Respuestas.Conflicto(cruce.Clave == clave
                ? $"El semestre {clave} ya está registrado."
                : $"Las fechas se cruzan con las del semestre {cruce.Clave}.");
        }

        periodo.Clave = clave;
        periodo.Inicio = inicio;
        periodo.Fin = fin;
        periodo.SolicitudesDesde = desde;
        periodo.SolicitudesHasta = hasta;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ClubesDbContext.EsDuplicado(ex))
        {
            return Respuestas.Conflicto($"El semestre {clave} ya está registrado.");
        }

        return Results.Ok(ToDto(periodo, HoraEscom.Hoy()));
    }

    private static PeriodoDto ToDto(Periodo p, DateOnly hoy) => new(
        p.Id,
        p.Clave,
        p.Inicio,
        p.Fin,
        p.SolicitudesDesde,
        p.SolicitudesHasta,
        EnCurso: p.Inicio <= hoy && hoy <= p.Fin,
        SolicitudesAbiertas: p.SolicitudesDesde <= hoy && hoy <= p.SolicitudesHasta);

    [GeneratedRegex("^[0-9]{5}$")]
    private static partial Regex ClaveRegex();

    public sealed record PeriodoRequest(
        string? Clave,
        DateOnly? Inicio,
        DateOnly? Fin,
        DateOnly? SolicitudesDesde,
        DateOnly? SolicitudesHasta);

    public sealed record PeriodoDto(
        int Id,
        string Clave,
        DateOnly Inicio,
        DateOnly Fin,
        DateOnly SolicitudesDesde,
        DateOnly SolicitudesHasta,
        bool EnCurso,
        bool SolicitudesAbiertas);

    public sealed record PlazoDto(bool Abierto, string? Periodo, DateOnly? Desde, DateOnly? Hasta);
}
