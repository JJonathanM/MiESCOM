using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using MiESCOM.Api.Alumnos;
using MiESCOM.Api.Auth;
using MiESCOM.Api.Data;
using MiESCOM.Api.Email;
using MiESCOM.Api.Integraciones;

var builder = WebApplication.CreateBuilder(args);

// =====================================================
// CONFIGURACIÓN DE SWAGGER
// =====================================================

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MiESCOM API",
        Version = "v1",
        Description = "API de servicios e integraciones del sistema MiESCOM.",
        Contact = new OpenApiContact
        {
            Name = "ESCOM - Instituto Politécnico Nacional"
        }
    });

    // Configuración de autenticación JWT
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Introduce el token JWT sin el prefijo Bearer."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

// =====================================================
// BASE DE DATOS
// =====================================================

var connectionString = builder.Configuration
    .GetConnectionString(MiEscomDbContext.ConnectionStringName);

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Falta la cadena de conexión ConnectionStrings:{MiEscomDbContext.ConnectionStringName}. " +
        "En desarrollo se guarda con dotnet user-secrets (ver la guía rápida).");
}

builder.Services.AddDbContext<MiEscomDbContext>(options => options
    .UseMySQL(connectionString)
    .UseSnakeCaseNamingConvention());

// =====================================================
// SERVICIOS
// =====================================================

var sessionSettings = SessionSettings.FromConfiguration(
    builder.Configuration);

var jwtSettings = JwtSettings.FromConfiguration(
    builder.Configuration, builder.Environment);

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

// =====================================================
// AUTENTICACIÓN JWT
// =====================================================

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters =
            jwtSettings.ValidationParameters();

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = TokenValidation.ValidateAsync
        };
    });

// =====================================================
// POLÍTICAS DE AUTORIZACIÓN
// =====================================================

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

// =====================================================
// RATE LIMITING
// =====================================================

var loginPerMinute = builder.Configuration
    .GetValue("RateLimits:LoginPerMinute", 10);

var registroPer15Minutes = builder.Configuration
    .GetValue("RateLimits:RegistroPer15Minutes", 5);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.OnRejected = (context, cancellationToken) =>
        new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Detail = "Hiciste demasiados intentos. Espera unos minutos y vuelve a intentarlo."
            },
            cancellationToken));

    options.AddPolicy(
        AuthEndpoints.LoginRateLimit,
        httpContext => RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginPerMinute,
                Window = TimeSpan.FromMinutes(1)
            }));

    options.AddPolicy(
        AuthEndpoints.RegistroRateLimit,
        httpContext => RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = registroPer15Minutes,
                Window = TimeSpan.FromMinutes(15)
            }));
});

// =====================================================
// CONSTRUCCIÓN DE LA APLICACIÓN
// =====================================================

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
        "No hay Jwt:Key configurada: se generó una llave temporal. " +
        "Al reiniciar el backend habrá que volver a iniciar sesión.");
}

if (app.Environment.IsDevelopment())
{
    await InicializadorBaseDeDatos.PrepararParaDesarrolloAsync(app);

    // Habilitar Swagger
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "./swagger/v1/swagger.json",
            "MiESCOM API v1");

        options.RoutePrefix = string.Empty;
        options.DocumentTitle = "MiESCOM API - Documentación";
        options.DisplayRequestDuration();
    });
}
else
{
    app.UseExceptionHandler();
}

// =====================================================
// MIDDLEWARE
// =====================================================

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// =====================================================
// ENDPOINTS
// =====================================================

app.MapAuthEndpoints();
app.MapAlumnoEndpoints();
app.MapIntegracionEndpoints();

app.Run();
