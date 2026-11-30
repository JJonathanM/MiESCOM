using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Api.Data;

namespace MiESCOM.Api.Auth;

/// <summary>Se ejecuta en cada petición con un token JWT válido (firma, emisor y vigencia ya revisados).</summary>
public static class TokenValidation
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var principal = context.Principal!;

        // Los tokens de integración no corresponden a una cuenta de alumno.
        if (principal.IsInRole(AuthClaims.IntegracionRole))
        {
            return;
        }

        var boleta = principal.FindFirst(AuthClaims.Subject)?.Value;
        var sello = principal.FindFirst(AuthClaims.SecurityStamp)?.Value;
        if (boleta is null || sello is null || !principal.IsInRole(AuthClaims.AlumnoRole))
        {
            context.Fail("Token incompleto.");
            return;
        }

        // Si cambió la contraseña (nuevo sello) o se desactivó la cuenta, el token deja de valer.
        var db = context.HttpContext.RequestServices.GetRequiredService<MiEscomDbContext>();
        var vigente = await db.Usuarios.AsNoTracking().AnyAsync(
            u => u.Boleta == boleta && u.Activo && u.SelloSeguridad == sello,
            context.HttpContext.RequestAborted);

        if (!vigente)
        {
            context.Fail("La sesión ya no es válida.");
        }
    }
}
