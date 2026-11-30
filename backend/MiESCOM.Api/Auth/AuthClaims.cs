using System.Security.Claims;
using MiESCOM.Api.Data;

namespace MiESCOM.Api.Auth;

/// <summary>Datos que viajan dentro del token JWT y nombres de los roles y políticas.</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string DisplayName = "display_name";
    public const string SecurityStamp = "sello";
    public const string MustChangePassword = "debe_cambiar_password";

    public const string AlumnoRole = "alumno";
    public const string IntegracionRole = "integracion";

    /// <summary>Alumno con sesión (aunque aún deba cambiar la contraseña temporal).</summary>
    public const string AlumnoPolicy = "Alumno";

    /// <summary>Alumno que ya cambió la contraseña temporal: puede usar las demás secciones.</summary>
    public const string PasswordChangedPolicy = "PasswordDefinitiva";

    /// <summary>Sistemas externos del profesor (endpoint POST privado).</summary>
    public const string IntegracionPolicy = "Integracion";

    public static string DisplayNameOf(Alumno alumno) => $"{alumno.Nombre} {alumno.PrimerApellido}";

    public static string Boleta(this ClaimsPrincipal user) => user.FindFirstValue(Subject)!;

    public static bool MustChange(this ClaimsPrincipal user) =>
        user.FindFirstValue(MustChangePassword) == "true";

    public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");
}
