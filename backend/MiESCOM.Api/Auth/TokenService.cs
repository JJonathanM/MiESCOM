using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MiESCOM.Api.Data;

namespace MiESCOM.Api.Auth;

public sealed record IssuedToken(string Token, int ExpiresInSeconds);

/// <summary>Emite los tokens JWT (firmados con HMAC-SHA256).</summary>
public sealed class TokenService(JwtSettings jwt, SessionSettings session, IConfiguration configuration)
{
    private readonly JsonWebTokenHandler handler = new();

    /// <summary>
    /// Token de un alumno. Dura el tiempo de inactividad (15 minutos): el frontend lo renueva
    /// con cada actividad llamando a GET /api/auth/me.
    /// </summary>
    public IssuedToken ForAlumno(Usuario usuario, Alumno alumno) =>
        Create(session.IdleTimeout, new Dictionary<string, object>
        {
            [AuthClaims.Subject] = usuario.Boleta,
            [AuthClaims.Role] = AuthClaims.AlumnoRole,
            [AuthClaims.DisplayName] = AuthClaims.DisplayNameOf(alumno),
            [AuthClaims.SecurityStamp] = usuario.SelloSeguridad,
            [AuthClaims.MustChangePassword] = usuario.PasswordTemporal ? "true" : "false",
        });

    /// <summary>Token de un sistema externo para el endpoint POST privado.</summary>
    public IssuedToken ForIntegracion(string clientId) =>
        Create(
            TimeSpan.FromMinutes(configuration.GetValue("Integracion:TokenMinutes", 60)),
            new Dictionary<string, object>
            {
                [AuthClaims.Subject] = clientId,
                [AuthClaims.Role] = AuthClaims.IntegracionRole,
            });

    private IssuedToken Create(TimeSpan lifetime, Dictionary<string, object> claims)
    {
        var now = DateTime.UtcNow;
        claims[JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N");

        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(jwt.Key, SecurityAlgorithms.HmacSha256),
        });

        return new IssuedToken(token, (int)lifetime.TotalSeconds);
    }
}
