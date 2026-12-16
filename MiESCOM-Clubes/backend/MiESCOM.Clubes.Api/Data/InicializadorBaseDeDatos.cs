using Microsoft.EntityFrameworkCore;
using MiESCOM.Clubes.Api.Auth;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>
/// En desarrollo, al arrancar:
/// 1. Aplica las migraciones de la base de datos del microservicio.
/// 2. Carga el catálogo inicial de 13 actividades (con modalidades de Fútbol), un semestre de prueba
///    y las cuentas demo de gestión que falten.
/// 3. Si DatosDeEjemplo es true, llena dos actividades con alumnos inventados.
/// </summary>
public static class InicializadorBaseDeDatos
{
    public const string DemoPassword = "ClubesDemo2026!";

    public static async Task PrepararParaDesarrolloAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubesDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<PasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<ClubesDbContext>>();

        try
        {
            await db.Database.MigrateAsync();
            await SeedActividadesAsync(db);
            await SeedPeriodoAsync(db);
            await SeedUsuariosGestionAsync(db, hasher);
            if (app.Configuration.GetValue("DatosDeEjemplo", false))
            {
                await DatosDeEjemplo.CargarAsync(db);
            }
            logger.LogInformation("Base de datos de Clubes lista (migraciones y catálogo inicial aplicados).");
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "No se pudo preparar la base de datos de Clubes. Verifica que Docker y MySQL (puerto 3307) estén activos.");
        }
    }

    private static async Task SeedActividadesAsync(ClubesDbContext db)
    {
        if (await db.Actividades.AnyAsync())
        {
            return;
        }

        var actividades = new List<Actividad>
        {
            new()
            {
                Slug = "futbol",
                Nombre = "Fútbol",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Elige la modalidad de tu interés: fútbol rápido o fútbol asociación.",
                Modalidades =
                [
                    new() { Slug = "futbol-rapido", Nombre = "Fútbol rápido" },
                    new() { Slug = "futbol-asociacion", Nombre = "Fútbol asociación" },
                ],
            },
            new()
            {
                Slug = "voleibol",
                Nombre = "Voleibol",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Entrenamiento y práctica en equipo de voleibol.",
            },
            new()
            {
                Slug = "futbol-americano",
                Nombre = "Fútbol americano",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Actividad deportiva de fútbol americano representativo.",
            },
            new()
            {
                Slug = "basquetbol",
                Nombre = "Básquetbol",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Práctica y encuentros deportivos de básquetbol.",
            },
            new()
            {
                Slug = "tocho",
                Nombre = "Tocho",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Fútbol bandera (tocho) enfocado en velocidad y trabajo en equipo.",
            },
            new()
            {
                Slug = "tenis-de-mesa",
                Nombre = "Tenis de mesa",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Entrenamiento de técnica, reflejos y juego en tenis de mesa.",
            },
            new()
            {
                Slug = "ajedrez",
                Nombre = "Ajedrez",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Desarrollo de estrategia, análisis y práctica competitiva de ajedrez.",
            },
            new()
            {
                Slug = "animacion",
                Nombre = "Animación",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Equipo de animación y porras representativo de la escuela.",
            },
            new()
            {
                Slug = "escolta",
                Nombre = "Escolta",
                Categoria = "deportiva",
                Tipo = "CLUB",
                Descripcion = "Escolta oficial para ceremonias y actos cívicos del instituto.",
            },
            new()
            {
                Slug = "artes-plasticas",
                Nombre = "Artes plásticas",
                Categoria = "cultural",
                Tipo = "TALLER",
                Descripcion = "Expresión artística mediante dibujo, pintura y técnicas visuales.",
            },
            new()
            {
                Slug = "musica",
                Nombre = "Música",
                Categoria = "cultural",
                Tipo = "TALLER",
                Descripcion = "Práctica instrumental, ensamble y formación musical.",
            },
            new()
            {
                Slug = "teatro",
                Nombre = "Teatro",
                Categoria = "cultural",
                Tipo = "TALLER",
                Descripcion = "Expresión escénica, actuación y montaje teatral.",
            },
            new()
            {
                Slug = "creacion-literaria",
                Nombre = "Creación literaria",
                Categoria = "cultural",
                Tipo = "TALLER",
                Descripcion = "Taller de lectura y escritura creativa en narrativa y poesía.",
            },
        };

        db.Actividades.AddRange(actividades);
        await db.SaveChangesAsync();
    }

    /// <summary>Fechas inventadas, alrededor de hoy, para poder probar sin registrar un semestre.</summary>
    private static async Task SeedPeriodoAsync(ClubesDbContext db)
    {
        if (await db.Periodos.AnyAsync())
        {
            return;
        }

        var hoy = HoraEscom.Hoy();
        db.Periodos.Add(new Periodo
        {
            Clave = "20271",
            Inicio = hoy.AddMonths(-1),
            Fin = hoy.AddMonths(5),
            SolicitudesDesde = hoy.AddMonths(-1),
            SolicitudesHasta = hoy.AddMonths(5),
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedUsuariosGestionAsync(ClubesDbContext db, PasswordHasher hasher)
    {
        (string Correo, string Nombre, string Rol, string? Actividad)[] cuentas =
        [
            ("presidente.futbol@escom.example.edu", "Presidente de Fútbol", AuthClaims.PresidenteRole, "futbol"),
            ("presidente.voleibol@escom.example.edu", "Presidente de Voleibol", AuthClaims.PresidenteRole, "voleibol"),
            ("profesor.musica@escom.example.edu", "Profesor de Música", AuthClaims.ProfesorRole, "musica"),
            ("pae.futbol@escom.example.edu", "PAE de Fútbol", AuthClaims.PaeRole, "futbol"),
            ("admin.clubes@escom.example.edu", "Administración de Actividades", AuthClaims.AdminRole, null),
        ];

        var existentes = await db.UsuariosGestion.Select(u => u.Correo).ToListAsync();
        var faltantes = cuentas.Where(c => !existentes.Contains(c.Correo)).ToList();
        if (faltantes.Count == 0)
        {
            return;
        }

        var actividades = await db.Actividades.ToDictionaryAsync(a => a.Slug, a => a.Id);
        var hash = hasher.Hash(DemoPassword);
        db.UsuariosGestion.AddRange(faltantes.Select(c => new UsuarioGestion
        {
            Correo = c.Correo,
            Nombre = c.Nombre,
            Rol = c.Rol,
            ActividadId = c.Actividad is null ? null : actividades[c.Actividad],
            PasswordHash = hash,
        }));
        await db.SaveChangesAsync();
    }
}
