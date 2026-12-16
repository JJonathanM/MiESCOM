using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using MiESCOM.Clubes.Api;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;
using MiESCOM.Clubes.Api.Email;
using MiESCOM.Clubes.Api.Endpoints;
using MiESCOM.Clubes.Api.Integracion;
using MiESCOM.Clubes.Api.Tareas;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MiESCOM Clubes API",
        Version = "v1",
        Description = "Microservicio de actividades culturales, deportivas e inscripciones a clubes.",
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Introduce el token JWT sin el prefijo Bearer.",
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var connectionString = builder.Configuration.GetConnectionString(ClubesDbContext.ConnectionStringName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Falta la cadena de conexión ConnectionStrings:{ClubesDbContext.ConnectionStringName}.");
}

builder.Services.AddDbContext<ClubesDbContext>(options => options
    .UseMySQL(connectionString)
    .UseSnakeCaseNamingConvention());

var jwtSettings = JwtSettings.FromConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton(SessionSettings.FromConfiguration(builder.Configuration));
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton(CitasSettings.FromConfiguration(builder.Configuration));
builder.Services.AddSingleton(AsistenciaSettings.FromConfiguration(builder.Configuration));
builder.Services.AddHostedService<TareasAutomaticas>();
builder.Services.AddProblemDetails();

// Correo, igual que en MiESCOM: Mailpit en desarrollo, la API institucional MSMail o un servidor SMTP.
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

var miEscomBaseUrl = builder.Configuration["MiEscom:BaseUrl"] ?? "http://localhost:5080";
builder.Services.AddSingleton<MiEscomTokenCache>();
builder.Services.AddHttpClient<MiEscomClient>(client =>
{
    client.BaseAddress = new Uri(miEscomBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = jwtSettings.ValidationParameters();
        options.Events = new JwtBearerEvents { OnTokenValidated = GestionTokenValidation.ValidateAsync };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthClaims.AlumnoPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.AlumnoRole)
        .RequireAssertion(context => !context.User.MustChange()))
    .AddPolicy(AuthClaims.GestionPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.RolesGestion))
    .AddPolicy(AuthClaims.AdminPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.AdminRole));

// Igual que en MiESCOM: intentos de inicio de sesión por minuto desde una misma dirección.
var loginPerMinute = builder.Configuration.GetValue("RateLimits:LoginPerMinute", 10);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, cancellationToken) =>
        new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Detail = "Hiciste demasiados intentos. Espera un minuto y vuelve a intentarlo.",
            },
            cancellationToken));

    options.AddPolicy(GestionAuthEndpoints.LoginRateLimit, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginPerMinute,
                Window = TimeSpan.FromMinutes(1),
            }));
});

var app = builder.Build();

app.Logger.LogInformation("Correos: {Proveedor}.", emailSettings.Provider);

if (app.Environment.IsDevelopment())
{
    await InicializadorBaseDeDatos.PrepararParaDesarrolloAsync(app);

    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("./swagger/v1/swagger.json", "MiESCOM Clubes API v1");
        options.RoutePrefix = string.Empty;
        options.DocumentTitle = "MiESCOM Clubes API - Documentación";
    });
}
else
{
    app.UseExceptionHandler();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapActividadesEndpoints();
app.MapInscripcionesAlumnoEndpoints();
app.MapGestionAuthEndpoints();
app.MapGestionInscripcionesEndpoints();
app.MapPeriodosEndpoints();
app.MapHorariosEndpoints();
app.MapAsistenciaEndpoints();
app.MapDiasSinClasesEndpoints();

app.Run();
