namespace MiESCOM.Clubes.Api.Auth;

/// <summary>
/// Tiempo sin actividad tras el cual se cierra la sesión de gestión; es lo que dura el token.
/// El frontend lo renueva con GET /api/gestion/auth/me mientras haya actividad, igual que en MiESCOM.
/// </summary>
public sealed record SessionSettings(TimeSpan IdleTimeout)
{
    private const int DefaultIdleTimeoutMinutes = 15;

    public static SessionSettings FromConfiguration(IConfiguration configuration)
    {
        var minutes = configuration.GetValue("Session:IdleTimeoutMinutes", DefaultIdleTimeoutMinutes);
        if (minutes <= 0)
        {
            throw new InvalidOperationException("Session:IdleTimeoutMinutes debe ser mayor que cero.");
        }

        return new SessionSettings(TimeSpan.FromMinutes(minutes));
    }
}
