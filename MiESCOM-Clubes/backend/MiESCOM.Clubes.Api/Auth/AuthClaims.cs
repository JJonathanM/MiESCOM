using System.Security.Claims;

namespace MiESCOM.Clubes.Api.Auth;

/// <summary>Claims y políticas compartidas para alumnos (JWT de MiESCOM) y gestión.</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string DisplayName = "display_name";
    public const string MustChangePassword = "debe_cambiar_password";
    public const string ActividadId = "actividad_id";
    public const string Correo = "correo";

    public const string AlumnoRole = "alumno";
    public const string PresidenteRole = "PRESIDENTE";
    public const string AdminRole = "ADMIN";

    public const string AlumnoPolicy = "Alumno";
    public const string GestionPolicy = "Gestion";

    public static string Boleta(this ClaimsPrincipal user) => user.FindFirstValue(Subject)!;

    public static string DisplayNameOrEmpty(this ClaimsPrincipal user) =>
        user.FindFirstValue(DisplayName) ?? string.Empty;

    public static bool MustChange(this ClaimsPrincipal user) =>
        user.FindFirstValue(MustChangePassword) == "true";

    public static int? ManagedActividadId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ActividadId);
        return int.TryParse(raw, out var id) ? id : null;
    }

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(AdminRole);
}
