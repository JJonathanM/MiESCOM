using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Endpoints;

public static class GestionAuthEndpoints
{
    public static void MapGestionAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/gestion/auth");

        auth.MapPost("/login", Login);
        auth.MapGet("/me", Me).RequireAuthorization(AuthClaims.GestionPolicy);
    }

    private static async Task<IResult> Login(
        LoginGestionRequest request,
        ClubesDbContext db,
        PasswordHasher hasher,
        TokenService tokens,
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

        if (usuario is null || !hasher.Verify(password, usuario.PasswordHash))
        {
            return Results.Unauthorized();
        }

        var token = tokens.ForGestion(usuario);
        return Results.Ok(ToResponse(usuario, token));
    }

    private static async Task<IResult> Me(
        ClaimsPrincipal user,
        ClubesDbContext db,
        TokenService tokens,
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

        return Results.Ok(ToResponse(usuario, tokens.ForGestion(usuario)));
    }

    private static GestionSessionResponse ToResponse(UsuarioGestion u, string token) => new(
        u.Id,
        u.Correo,
        u.Nombre,
        u.Rol,
        u.ActividadId,
        u.Actividad?.Nombre,
        token);

    public sealed record LoginGestionRequest(string? Correo, string? Password);

    public sealed record GestionSessionResponse(
        int Id,
        string Correo,
        string Nombre,
        string Rol,
        int? ActividadId,
        string? ActividadNombre,
        string Token);
}
