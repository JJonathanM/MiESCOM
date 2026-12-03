using Microsoft.EntityFrameworkCore;

namespace MiESCOM.Api.Data;

/// <summary>
/// En desarrollo, al arrancar:
/// 1. Aplica las migraciones pendientes.
/// 2. Carga los alumnos de prueba del archivo DatosDePrueba:Archivo (DATOS_PRUEBA_ARCHIVO en .env)
///    o, si no se configuró, de database/datos-prueba.csv (alumnos inventados).
/// Si la base de datos no responde, la aplicación arranca igual y lo indica en la consola.
/// </summary>
public static class InicializadorBaseDeDatos
{
    public static async Task PrepararParaDesarrolloAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MiEscomDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<MiEscomDbContext>>();

        try
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Base de datos lista (migraciones aplicadas).");

            var archivo = app.Configuration["DatosDePrueba:Archivo"];
            var propio = !string.IsNullOrWhiteSpace(archivo);
            if (!propio)
            {
                archivo = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "database", "datos-prueba.csv"));
            }

            var cargados = await DatosDePrueba.CargarAsync(db, archivo!, logger);
            logger.LogInformation(
                "Alumnos de prueba cargados de {Origen}: {Cargados}.",
                propio ? "tu archivo (DATOS_PRUEBA_ARCHIVO)" : "database/datos-prueba.csv",
                cargados);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "No se pudo preparar la base de datos. ¿Está abierto Docker Desktop y corriendo MySQL (docker compose up -d), " +
                "y la cadena de conexión tiene la contraseña del archivo .env? El inicio de sesión no funcionará hasta resolverlo.");
        }
    }
}
