using Microsoft.AspNetCore.Identity;

namespace MiESCOM.Clubes.Api.Auth;

/// <summary>Hash y verificación de contraseñas para cuentas de gestión.</summary>
public sealed class PasswordHasher
{
    private readonly PasswordHasher<string> inner = new();

    public string Hash(string password) => inner.HashPassword("gestion", password);

    public bool Verify(string password, string hash) =>
        inner.VerifyHashedPassword("gestion", hash, password) is not PasswordVerificationResult.Failed;
}
