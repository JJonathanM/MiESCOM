using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace MiESCOM.Api.Auth;

/// <summary>
/// Firma de los tokens JWT (sección Jwt de la configuración).
/// La llave (Jwt:Key) nunca va en el repo. En desarrollo, si no se configura, se genera una
/// aleatoria al arrancar: los tokens dejan de valer al reiniciar el backend y hay que volver
/// a iniciar sesión. Fuera de desarrollo es obligatoria y debe tener al menos 32 caracteres.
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
                throw new InvalidOperationException("Falta la llave para firmar los tokens (Jwt:Key).");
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
