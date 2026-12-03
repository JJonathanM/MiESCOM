using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Api.Alumnos;
using MiESCOM.Api.Auth;
using MiESCOM.Api.Data;
using MiESCOM.Api.Email;
using MiESCOM.Api.Integraciones;

var builder = WebApplication.CreateBuilder(args);

// Base de datos MySQL. La cadena de conexión no va en el repo: en desarrollo se guarda con
// "dotnet user-secrets" (ver la guía rápida).
var connectionString = builder.Configuration.GetConnectionString(MiEscomDbContext.ConnectionStringName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Falta la cadena de conexión ConnectionStrings:{MiEscomDbContext.ConnectionStringName}. " +
        "En desarrollo se guarda con dotnet user-secrets (ver la guía rápida).");
}

builder.Services.AddDbContext<MiEscomDbContext>(options => options
    .UseMySQL(connectionString)
    .UseSnakeCaseNamingConvention());

var sessionSettings = SessionSettings.FromConfiguration(builder.Configuration);
var jwtSettings = JwtSettings.FromConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(sessionSettings);
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<PasswordHasher>();

// Correo: Mailpit en desarrollo (por defecto), la API institucional MSMail o un servidor SMTP.
var emailSettings = EmailSettings.FromConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(emailSettings);
if (emailSettings.Provider == EmailProvider.MSMail)
{
    builder.Services.AddHttpClient(MSMailEmailSender.HttpClientName, client =>
    {
        client.BaseAddress = emailSettings.MSMail!.BaseUrl;
        client.Timeout = TimeSpan.FromSeconds(20);
    });
    builder.Services.AddSingleton<IEmailSender, MSMailEmailSender>();
}
else
{
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
}
builder.Services.AddProblemDetails();

// Autenticación con tokens JWT en el encabezado Authorization: Bearer.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = jwtSettings.ValidationParameters();
        options.Events = new JwtBearerEvents { OnTokenValidated = TokenValidation.ValidateAsync };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthClaims.AlumnoPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.AlumnoRole))
    .AddPolicy(AuthClaims.PasswordChangedPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.AlumnoRole)
        .RequireAssertion(context => !context.User.MustChange()))
    .AddPolicy(AuthClaims.IntegracionPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.IntegracionRole));

// Límite de intentos por dirección de red, porque las boletas son fáciles de adivinar.
var loginPerMinute = builder.Configuration.GetValue("RateLimits:LoginPerMinute", 10);
var registroPer15Minutes = builder.Configuration.GetValue("RateLimits:RegistroPer15Minutes", 5);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, cancellationToken) =>
        new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Detail = "Hiciste demasiados intentos. Espera unos minutos y vuelve a intentarlo.",
            },
            cancellationToken));

    options.AddPolicy(AuthEndpoints.LoginRateLimit, httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = loginPerMinute, Window = TimeSpan.FromMinutes(1) }));

    options.AddPolicy(AuthEndpoints.RegistroRateLimit, httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = registroPer15Minutes, Window = TimeSpan.FromMinutes(15) }));
});

var app = builder.Build();

app.Logger.LogInformation(
    "Correos: {Proveedor}.",
    emailSettings.Provider switch
    {
        EmailProvider.Mailpit => "Mailpit (se ven en http://localhost:8025; no se envían a nadie)",
        EmailProvider.MSMail => $"API institucional MSMail ({emailSettings.MSMail!.BaseUrl})",
        _ => $"SMTP ({emailSettings.Smtp!.Host})",
    });

if (jwtSettings.IsKeyGenerated)
{
    app.Logger.LogWarning(
        "No hay Jwt:Key configurada: se generó una llave temporal. Al reiniciar el backend habrá que volver a iniciar sesión.");
}

if (app.Environment.IsDevelopment())
{
    await InicializadorBaseDeDatos.PrepararParaDesarrolloAsync(app);
}
else
{
    // Fuera de desarrollo, los errores inesperados responden 500 sin detalles internos.
    app.UseExceptionHandler();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAuthEndpoints();
app.MapAlumnoEndpoints();
app.MapIntegracionEndpoints();

app.Run();
