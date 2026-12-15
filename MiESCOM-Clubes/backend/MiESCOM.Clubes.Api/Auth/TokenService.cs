using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using MiESCOM.Clubes.Api.Data;

namespace MiESCOM.Clubes.Api.Auth;

/// <summary>Emite tokens JWT para cuentas del portal de gestión (presidentes y administración).</summary>
public sealed class TokenService(JwtSettings settings)
{
    private static readonly TimeSpan GestionLifetime = TimeSpan.FromHours(8);

    private readonly SigningCredentials credentials = new(settings.Key, SecurityAlgorithms.HmacSha256);
    private readonly JwtSecurityTokenHandler handler = new();

    public string ForGestion(UsuarioGestion usuario)
    {
        var claims = new List<Claim>
        {
            new(AuthClaims.Subject, usuario.Id.ToString()),
            new(AuthClaims.Correo, usuario.Correo),
            new(AuthClaims.DisplayName, usuario.Nombre),
            new(AuthClaims.Role, usuario.Rol),
        };

        if (usuario.ActividadId is int actividadId)
        {
            claims.Add(new(AuthClaims.ActividadId, actividadId.ToString()));
        }

        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            notBefore: now,
            expires: now.Add(GestionLifetime),
            signingCredentials: credentials);

        return handler.WriteToken(token);
    }
}
