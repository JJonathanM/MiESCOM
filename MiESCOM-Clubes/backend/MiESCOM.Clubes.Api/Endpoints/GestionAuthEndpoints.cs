using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

public static class GestionAuthEndpoints
{
    public const string LoginRateLimit = "login-gestion";

    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public static void MapGestionAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/gestion/auth");

        auth.MapPost("/login", Login).RequireRateLimiting(LoginRateLimit);
        auth.MapGet("/me", Me).RequireAuthorization(AuthClaims.GestionPolicy);
    }

    private static async Task<IResult> Login(
        LoginGestionRequest request,
        ClubesDbContext db,
        PasswordHasher hasher,
        TokenService tokens,
        SessionSettings session,
        CancellationToken cancellationToken)
    {
        var correo = request.Correo?.Trim().ToLowerInvariant() ?? "";
        var password = request.Password ?? "";

        if (string.IsNullOrEmpty(correo) || string.IsNullOrEmpty(password))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: "Ingresa correo y contraseña.");
        }

        var usuario = await db.UsuariosGestion
            .Include(u => u.Actividad)
            .FirstOrDefaultAsync(u => u.Correo == correo && u.Activo, cancellationToken);

        if (usuario is null)
        {
            hasher.SimulateVerify(password);
            return Results.Unauthorized();
        }

        var now = DateTime.UtcNow;
        if (usuario.BloqueadoHasta > now)
        {
            return Locked(usuario.BloqueadoHasta.Value - now);
        }

        if (!hasher.Verify(password, usuario.PasswordHash))
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= MaxFailedAttempts)
            {
                usuario.IntentosFallidos = 0;
                usuario.BloqueadoHasta = now + LockoutDuration;
                await db.SaveChangesAsync(cancellationToken);
                return Locked(LockoutDuration);
            }

            await db.SaveChangesAsync(cancellationToken);
            return Results.Unauthorized();
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(ToResponse(usuario, tokens, session));
    }

    private static IResult Locked(TimeSpan remaining)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
        return Results.Problem(
            statusCode: StatusCodes.Status423Locked,
            detail: $"Por seguridad, la cuenta se bloqueó tras {MaxFailedAttempts} intentos fallidos. " +
                $"Intenta de nuevo en {minutes} {(minutes == 1 ? "minuto" : "minutos")}.");
    }

    private static async Task<IResult> Me(
        ClaimsPrincipal user,
        ClubesDbContext db,
        TokenService tokens,
        SessionSettings session,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(user.FindFirstValue(AuthClaims.Subject), out var id))
        {
            return Results.Unauthorized();
        }

        var usuario = await db.UsuariosGestion
            .AsNoTracking()
            .Include(u => u.Actividad)
            .FirstOrDefaultAsync(u => u.Id == id && u.Activo, cancellationToken);

        if (usuario is null)
        {
            return Results.Unauthorized();
        }

        return Results.Ok(ToResponse(usuario, tokens, session));
    }

    private static GestionSessionResponse ToResponse(UsuarioGestion u, TokenService tokens, SessionSettings session) => new(
        u.Id,
        u.Correo,
        u.Nombre,
        u.Rol,
        u.ActividadId,
        u.Actividad?.Nombre,
        tokens.ForGestion(u),
        (int)session.IdleTimeout.TotalSeconds);

    public sealed record LoginGestionRequest(string? Correo, string? Password);

    public sealed record GestionSessionResponse(
        int Id,
        string Correo,
        string Nombre,
        string Rol,
        int? ActividadId,
        string? ActividadNombre,
        string Token,
        int IdleTimeoutSeconds);
}
