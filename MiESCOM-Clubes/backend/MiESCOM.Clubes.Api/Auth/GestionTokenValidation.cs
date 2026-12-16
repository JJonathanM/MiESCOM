using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Auth;

/// <summary>
/// Se ejecuta en cada petición con un token válido. Si la cuenta de gestión se desactivó o le
/// cambiaron el rol o la actividad, su token deja de valer aunque no haya vencido.
/// </summary>
public static class GestionTokenValidation
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var user = context.Principal!;

        // Los tokens de alumno los emite MiESCOM; aquí no hay una cuenta con qué compararlos.
        var rol = user.FindFirst(AuthClaims.Role)?.Value;
        if (!AuthClaims.RolesGestion.Contains(rol))
        {
            return;
        }

        if (!int.TryParse(user.FindFirst(AuthClaims.Subject)?.Value, out var id))
        {
            context.Fail("Token incompleto.");
            return;
        }

        var actividadId = user.ManagedActividadId();
        var db = context.HttpContext.RequestServices.GetRequiredService<ClubesDbContext>();
        var vigente = await db.UsuariosGestion.AsNoTracking().AnyAsync(
            u => u.Id == id && u.Activo && u.Rol == rol && u.ActividadId == actividadId,
            context.HttpContext.RequestAborted);

        if (!vigente)
        {
            context.Fail("La sesión ya no es válida.");
        }
    }
}
