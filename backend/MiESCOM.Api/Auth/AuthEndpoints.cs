using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Api.Data;
using MiESCOM.Api.Email;

namespace MiESCOM.Api.Auth;

public static class AuthEndpoints
{
    public const string LoginRateLimit = "login";
    public const string RegistroRateLimit = "registro";

    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapPost("/login", Login).RequireRateLimiting(LoginRateLimit);
        auth.MapGet("/me", GetCurrentUser).RequireAuthorization(AuthClaims.AlumnoPolicy);
        auth.MapPost("/registro", Registro).RequireRateLimiting(RegistroRateLimit);
        auth.MapPost("/cambiar-password", CambiarPassword)
            .RequireAuthorization(AuthClaims.AlumnoPolicy)
            .RequireRateLimiting(LoginRateLimit);
        auth.MapPost("/integracion/token", TokenIntegracion).RequireRateLimiting(LoginRateLimit);
    }

    /// <summary>Inicia sesión y entrega el token JWT que el frontend envía en cada petición.</summary>
    private static async Task<IResult> Login(
        LoginRequest request,
        MiEscomDbContext db,
        PasswordHasher hasher,
        TokenService tokens,
        CancellationToken cancellationToken)
    {
        if (!BoletaFormat.IsValid(request.Boleta))
        {
            return InvalidBoleta();
        }

        var password = request.Password ?? string.Empty;
        var usuario = await db.Usuarios
            .Include(u => u.Alumno)
            .FirstOrDefaultAsync(u => u.Boleta == request.Boleta, cancellationToken);

        if (usuario is null || !usuario.Activo)
        {
            hasher.SimulateVerify(password);
            return Results.Unauthorized();
        }

        var now = DateTime.UtcNow;
        if (usuario.BloqueadoHasta > now)
        {
            return Locked(usuario.BloqueadoHasta.Value - now);
        }

        if (!hasher.Verify(password, usuario.PasswordHash, out var needsRehash))
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= MaxFailedAttempts)
            {
                usuario.IntentosFallidos = 0;
                usuario.BloqueadoHasta = now + LockoutDuration;
                await db.SaveChangesAsync(cancellationToken);
                return Locked(LockoutDuration);
            }

            await db.SaveChangesAsync(cancellationToken);
            return Results.Unauthorized();
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        usuario.UltimoAcceso = now;
        if (needsRehash)
        {
            usuario.PasswordHash = hasher.Hash(password);
        }
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(SessionResponse.For(usuario, usuario.Alumno, tokens));
    }

    /// <summary>
    /// Datos de la sesión y un token nuevo. El frontend lo llama al abrir la página y con la
    /// actividad del alumno (como máximo una vez por minuto), así el token de 15 minutos se renueva
    /// mientras haya actividad.
    /// </summary>
    private static async Task<IResult> GetCurrentUser(
        ClaimsPrincipal user,
        MiEscomDbContext db,
        TokenService tokens,
        CancellationToken cancellationToken)
    {
        var boleta = user.Boleta();
        var usuario = await db.Usuarios
            .AsNoTracking()
            .Include(u => u.Alumno)
            .FirstOrDefaultAsync(u => u.Boleta == boleta, cancellationToken);

        return usuario is null
            ? Results.Unauthorized()
            : Results.Ok(SessionResponse.For(usuario, usuario.Alumno, tokens));
    }

    /// <summary>
    /// Crea la cuenta de un alumno que existe en la tabla de alumnos y le envía por correo
    /// una contraseña temporal. Al entrar con ella se le pide cambiarla.
    /// </summary>
    private static async Task<IResult> Registro(
        RegistroRequest request,
        MiEscomDbContext db,
        PasswordHasher hasher,
        IEmailSender emailSender,
        EmailSettings emailSettings,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!BoletaFormat.IsValid(request.Boleta))
        {
            return InvalidBoleta();
        }

        var alumno = await db.Alumnos
            .Include(a => a.Usuario)
            .FirstOrDefaultAsync(a => a.Boleta == request.Boleta, cancellationToken);

        if (alumno is null)
        {
            return Problem(
                StatusCodes.Status404NotFound,
                "No encontramos esa boleta en el registro de alumnos de ESCOM. Verifica que esté bien escrita.");
        }
        if (alumno.Usuario is not null)
        {
            return AlreadyRegistered();
        }

        var correo = (alumno.EmailInstitucional ?? alumno.EmailPersonal)?.Trim();
        if (string.IsNullOrEmpty(correo))
        {
            return Problem(
                StatusCodes.Status422UnprocessableEntity,
                "No tienes un correo registrado para enviarte la contraseña. Acude a Gestión Escolar para actualizar tus datos.");
        }

        var temporal = PasswordRules.GenerateTemporary();
        db.Usuarios.Add(new Usuario
        {
            Boleta = alumno.Boleta,
            PasswordHash = hasher.Hash(temporal),
            PasswordTemporal = true,
            SelloSeguridad = AuthClaims.NewSecurityStamp(),
            Activo = true,
        });

        // La cuenta solo queda guardada si el correo se envió; si falla, el alumno puede reintentar.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Dos solicitudes al mismo tiempo con la misma boleta.
            return AlreadyRegistered();
        }

        try
        {
            var mensaje = CorreoContrasenaTemporal.Crear(
                correo, alumno.Nombre, alumno.Boleta, temporal, emailSettings.LoginUrl);
            await emailSender.SendAsync(mensaje, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            loggerFactory.CreateLogger("MiESCOM.Registro")
                .LogError(ex, "No se pudo enviar el correo de registro de la boleta {Boleta}.", alumno.Boleta);
            return Problem(
                StatusCodes.Status503ServiceUnavailable,
                "No se pudo enviar el correo con tu contraseña. Intenta de nuevo más tarde.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new RegistroResponse(CorreoContrasenaTemporal.Enmascarar(correo)));
    }

    private static async Task<IResult> CambiarPassword(
        CambiarPasswordRequest request,
        ClaimsPrincipal user,
        MiEscomDbContext db,
        PasswordHasher hasher,
        TokenService tokens,
        CancellationToken cancellationToken)
    {
        var boleta = user.Boleta();
        var usuario = await db.Usuarios
            .Include(u => u.Alumno)
            .FirstOrDefaultAsync(u => u.Boleta == boleta, cancellationToken);

        if (usuario is null)
        {
            return Results.Unauthorized();
        }

        var actual = request.PasswordActual ?? string.Empty;
        var nueva = request.PasswordNueva ?? string.Empty;

        if (!hasher.Verify(actual, usuario.PasswordHash, out _))
        {
            return FieldProblem(
                "passwordActual",
                usuario.PasswordTemporal
                    ? "La contraseña temporal no es correcta."
                    : "La contraseña actual no es correcta.");
        }

        var error = PasswordRules.Validate(nueva, boleta);
        if (error is not null)
        {
            return FieldProblem("passwordNueva", error);
        }
        if (nueva == actual)
        {
            return FieldProblem("passwordNueva", "La nueva contraseña debe ser distinta de la actual.");
        }

        usuario.PasswordHash = hasher.Hash(nueva);
        usuario.PasswordTemporal = false;
        usuario.IntentosFallidos = 0;
        // El nuevo sello invalida los tokens de otros dispositivos; aquí se entrega uno nuevo.
        usuario.SelloSeguridad = AuthClaims.NewSecurityStamp();
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(SessionResponse.For(usuario, usuario.Alumno, tokens));
    }

    /// <summary>
    /// Token para los sistemas externos del profesor (endpoint POST privado). Las credenciales se
    /// configuran en Integracion:ClientId e Integracion:ClientSecret, fuera del repo.
    /// </summary>
    private static IResult TokenIntegracion(
        TokenIntegracionRequest request,
        IConfiguration configuration,
        TokenService tokens)
    {
        var clientId = configuration["Integracion:ClientId"];
        var clientSecret = configuration["Integracion:ClientSecret"];

        var configured = !string.IsNullOrEmpty(clientId) && !string.IsNullOrEmpty(clientSecret);
        var valid = configured
            && FixedTimeEquals(request.ClientId, clientId!)
            && FixedTimeEquals(request.ClientSecret, clientSecret!);

        if (!valid)
        {
            return Results.Unauthorized();
        }

        var issued = tokens.ForIntegracion(clientId!);
        return Results.Ok(new TokenIntegracionResponse(issued.Token, "Bearer", issued.ExpiresInSeconds));
    }

    private static bool FixedTimeEquals(string? value, string expected) =>
        value is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value), Encoding.UTF8.GetBytes(expected));

    private static IResult InvalidBoleta() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["boleta"] = [$"La boleta debe tener {BoletaFormat.Length} dígitos."],
        });

    private static IResult AlreadyRegistered() =>
        Problem(StatusCodes.Status409Conflict, "Esta boleta ya tiene una cuenta. Inicia sesión con tu contraseña.");

    private static IResult Locked(TimeSpan remaining)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
        return Problem(
            StatusCodes.Status423Locked,
            $"Por seguridad, tu cuenta se bloqueó tras {MaxFailedAttempts} intentos fallidos. " +
            $"Intenta de nuevo en {minutes} {(minutes == 1 ? "minuto" : "minutos")}.");
    }

    private static IResult Problem(int statusCode, string detail) =>
        Results.Problem(statusCode: statusCode, detail: detail);

    private static IResult FieldProblem(string field, string detail) =>
        Results.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            detail: detail,
            extensions: new Dictionary<string, object?> { ["campo"] = field });

    private sealed record LoginRequest(string? Boleta, string? Password);

    private sealed record RegistroRequest(string? Boleta);

    private sealed record RegistroResponse(string Correo);

    private sealed record CambiarPasswordRequest(string? PasswordActual, string? PasswordNueva);

    private sealed record TokenIntegracionRequest(string? ClientId, string? ClientSecret);

    private sealed record TokenIntegracionResponse(string Token, string TokenType, int ExpiresIn);

    /// <summary>
    /// Sesión del alumno. El token se envía en el encabezado Authorization: Bearer y dura
    /// el tiempo de inactividad (idleTimeoutSeconds).
    /// </summary>
    private sealed record SessionResponse(
        string Token,
        string TokenType,
        string Boleta,
        string DisplayName,
        bool MustChangePassword,
        int IdleTimeoutSeconds)
    {
        public static SessionResponse For(Usuario usuario, Alumno alumno, TokenService tokens)
        {
            var issued = tokens.ForAlumno(usuario, alumno);
            return new(
                issued.Token,
                "Bearer",
                usuario.Boleta,
                AuthClaims.DisplayNameOf(alumno),
                usuario.PasswordTemporal,
                issued.ExpiresInSeconds);
        }
    }
}
