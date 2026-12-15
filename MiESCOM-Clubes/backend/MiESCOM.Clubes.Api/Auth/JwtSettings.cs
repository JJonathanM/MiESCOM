using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace MiESCOM.Clubes.Api.Auth;

/// <summary>
/// Configuración JWT. En desarrollo comparte Jwt:Key con MiESCOM para validar los tokens de alumnos
/// hasta que el API Gateway centralice la verificación.
/// </summary>
public sealed record JwtSettings(SymmetricSecurityKey Key, string Issuer, string Audience, bool IsKeyGenerated)
{
    private const int MinKeyLength = 32;

    public static JwtSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("Jwt");
        var issuer = section["Issuer"] ?? "MiESCOM";
        var audience = section["Audience"] ?? "MiESCOM";
        var key = section["Key"];

        if (string.IsNullOrEmpty(key))
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException("Falta la llave JWT (Jwt:Key).");
            }

            return new JwtSettings(new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64)), issuer, audience, true);
        }

        if (key.Length < MinKeyLength)
        {
            throw new InvalidOperationException($"Jwt:Key debe tener al menos {MinKeyLength} caracteres.");
        }

        return new JwtSettings(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), issuer, audience, false);
    }

    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = Key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = AuthClaims.Subject,
        RoleClaimType = AuthClaims.Role,
    };
}
