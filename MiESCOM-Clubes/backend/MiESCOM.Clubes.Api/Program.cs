using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using MiESCOM.Clubes.Api.Auth;
using MiESCOM.Clubes.Api.Data;
using MiESCOM.Clubes.Api.Email;
using MiESCOM.Clubes.Api.Endpoints;
using MiESCOM.Clubes.Api.Integracion;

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
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<CitaEmailSender>();
builder.Services.AddProblemDetails();

var miEscomBaseUrl = builder.Configuration["MiEscom:BaseUrl"] ?? "http://localhost:5080";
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
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthClaims.AlumnoPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.AlumnoRole)
        .RequireAssertion(context => !context.User.MustChange()))
    .AddPolicy(AuthClaims.GestionPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(AuthClaims.PresidenteRole, AuthClaims.AdminRole));

var app = builder.Build();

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

app.MapActividadesEndpoints();
app.MapInscripcionesAlumnoEndpoints();
app.MapGestionAuthEndpoints();
app.MapGestionInscripcionesEndpoints();

app.Run();
