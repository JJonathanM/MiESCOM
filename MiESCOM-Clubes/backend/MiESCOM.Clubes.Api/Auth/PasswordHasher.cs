using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;

namespace MiESCOM.Clubes.Api.Auth;

/// <summary>Hash y verificación de contraseñas para cuentas de gestión.</summary>
public sealed class PasswordHasher
{
    private readonly PasswordHasher<string> inner = new();
    private readonly Lazy<string> dummyHash;

    public PasswordHasher() =>
        dummyHash = new Lazy<string>(() => Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))));

    public string Hash(string password) => inner.HashPassword("gestion", password);

    public bool Verify(string password, string hash) =>
        inner.VerifyHashedPassword("gestion", hash, password) is not PasswordVerificationResult.Failed;

    /// <summary>
    /// Hace el mismo trabajo que una verificación real, para que el tiempo de respuesta
    /// no revele si un correo tiene cuenta.
    /// </summary>
    public void SimulateVerify(string password) => Verify(password, dummyHash.Value);
}
