using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>Base de datos propia del microservicio de Gestión de Clubes y Actividades.</summary>
public sealed class ClubesDbContext(DbContextOptions<ClubesDbContext> options) : DbContext(options)
{
    public const string ConnectionStringName = "MiEscomClubes";

    public DbSet<Actividad> Actividades => Set<Actividad>();
    public DbSet<ActividadModalidad> ActividadesModalidades => Set<ActividadModalidad>();
    public DbSet<UsuarioGestion> UsuariosGestion => Set<UsuarioGestion>();
    public DbSet<Inscripcion> Inscripciones => Set<Inscripcion>();
    public DbSet<Periodo> Periodos => Set<Periodo>();
    public DbSet<Horario> Horarios => Set<Horario>();
    public DbSet<Sesion> Sesiones => Set<Sesion>();
    public DbSet<DiaSinClases> DiasSinClases => Set<DiaSinClases>();
    public DbSet<Alumno> Alumnos => Set<Alumno>();

    /// <summary>
    /// Guarda los cambios de una solicitud. Devuelve false, sin guardar nada, si otra petición le
    /// cambió el estado desde que se leyó.
    /// </summary>
    public async Task<bool> GuardarSiNoCambioAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <summary>Indica si el guardado falló porque ya existe otro registro con la misma llave única.</summary>
    public static bool EsDuplicado(DbUpdateException ex) =>
        ex.InnerException is MySqlException { Number: (int)MySqlErrorCode.DuplicateKeyEntry };

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<FechaUtcConverter>();
        configurationBuilder.Properties<DateOnly>().HaveConversion<FechaLocalConverter>().HaveColumnType("date");
        configurationBuilder.Properties<TimeOnly>().HaveConversion<HoraLocalConverter>().HaveColumnType("time");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Las reglas (CHECK) repiten en la base lo que ya valida la API, por si los datos se
        // modifican por fuera de ella. Al agregar un estado, rol o tipo hay que actualizarlas.
        modelBuilder.Entity<Actividad>().ToTable("actividad", t =>
        {
            t.HasCheckConstraint("ck_actividad_categoria", "categoria IN ('deportiva', 'cultural')");
            t.HasCheckConstraint("ck_actividad_tipo", "tipo IN ('CLUB', 'TALLER')");
        });
        modelBuilder.Entity<ActividadModalidad>().ToTable("actividad_modalidad");
        modelBuilder.Entity<UsuarioGestion>().ToTable("usuario_gestion", t =>
            t.HasCheckConstraint("ck_usuario_gestion_rol", "rol IN ('PRESIDENTE', 'PROFESOR', 'PAE', 'ADMIN')"));
        modelBuilder.Entity<Inscripcion>().ToTable("inscripcion", t =>
        {
            t.HasCheckConstraint(
                "ck_inscripcion_estado",
                "estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'CANCELADA', 'NO_SE_PRESENTO', 'BAJA_POR_FALTAS')");
            t.HasCheckConstraint(
                "ck_inscripcion_datos_estado",
                "(estado <> 'CITADO' OR (cita_fecha_hora IS NOT NULL AND cita_lugar IS NOT NULL)) " +
                "AND (estado <> 'ACEPTADO' OR aceptada_en IS NOT NULL) " +
                "AND (estado <> 'CANCELADA' OR cancelada_en IS NOT NULL) " +
                "AND (estado NOT IN ('NO_SE_PRESENTO', 'BAJA_POR_FALTAS') OR cerrada_en IS NOT NULL)");
        });
        modelBuilder.Entity<Periodo>().ToTable("periodo", t =>
        {
            t.HasCheckConstraint("ck_periodo_fechas", "inicio < fin AND solicitudes_desde <= solicitudes_hasta");
        });
        modelBuilder.Entity<Horario>().ToTable("horario", t =>
        {
            t.HasCheckConstraint("ck_horario_dia", "dia_semana BETWEEN 1 AND 7");
            t.HasCheckConstraint("ck_horario_horas", "hora_inicio < hora_fin");
        });
        modelBuilder.Entity<Sesion>().ToTable("sesion");
        modelBuilder.Entity<Asistencia>().ToTable("asistencia");
        modelBuilder.Entity<DiaSinClases>().ToTable("dia_sin_clases", t =>
            t.HasCheckConstraint("ck_dia_sin_clases_fechas", "desde <= hasta"));
        modelBuilder.Entity<Alumno>().ToTable("alumno");

        modelBuilder.Entity<Actividad>(e =>
        {
            e.Property(a => a.Slug).HasMaxLength(50);
            e.HasIndex(a => a.Slug).IsUnique();
            e.Property(a => a.Nombre).HasMaxLength(100);
            e.Property(a => a.Categoria).HasMaxLength(20);
            e.Property(a => a.Tipo).HasMaxLength(20);
            e.Property(a => a.Descripcion).HasMaxLength(500);
        });

        modelBuilder.Entity<ActividadModalidad>(e =>
        {
            e.Property(m => m.Slug).HasMaxLength(50);
            e.Property(m => m.Nombre).HasMaxLength(100);
            e.HasIndex(m => new { m.ActividadId, m.Slug }).IsUnique();

            e.HasOne(m => m.Actividad)
                .WithMany(a => a.Modalidades)
                .HasForeignKey(m => m.ActividadId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UsuarioGestion>(e =>
        {
            e.Property(u => u.Correo).HasMaxLength(254);
            e.HasIndex(u => u.Correo).IsUnique();
            e.Property(u => u.Nombre).HasMaxLength(150);
            e.Property(u => u.Rol).HasMaxLength(30);
            e.Property(u => u.PasswordHash).HasMaxLength(500);

            e.HasOne(u => u.Actividad)
                .WithMany()
                .HasForeignKey(u => u.ActividadId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Inscripcion>(e =>
        {
            e.Property(i => i.Boleta).HasMaxLength(10);
            // Nombre y dos apellidos de hasta 100 caracteres en MiESCOM, con sus espacios.
            e.Property(i => i.NombreAlumno).HasMaxLength(302);
            // Un cambio solo se guarda si el estado sigue siendo el que se leyó. Así no pueden
            // ganar los dos si el presidente acepta justo cuando el alumno cancela.
            e.Property(i => i.Estado).HasMaxLength(20).IsConcurrencyToken();
            e.Property(i => i.CitaLugar).HasMaxLength(Inscripcion.CitaLugarMaxLength);
            e.Property(i => i.CitaMensaje).HasMaxLength(Inscripcion.CitaMensajeMaxLength);
            e.Property(i => i.ClaveVigente).HasMaxLength(40).HasComputedColumnSql(
                "CASE WHEN estado IN ('PENDIENTE', 'CITADO', 'ACEPTADO', 'BAJA_POR_FALTAS') " +
                "THEN CONCAT(boleta, '-', periodo_id, '-', actividad_id, '-', COALESCE(modalidad_id, 0)) END");
            e.HasIndex(i => i.ClaveVigente).IsUnique();
            e.HasIndex(i => new { i.Boleta, i.ActividadId, i.ModalidadId });
            e.HasIndex(i => new { i.ActividadId, i.Estado });

            e.HasOne(i => i.Periodo)
                .WithMany()
                .HasForeignKey(i => i.PeriodoId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(i => i.Actividad)
                .WithMany()
                .HasForeignKey(i => i.ActividadId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(i => i.Modalidad)
                .WithMany()
                .HasForeignKey(i => i.ModalidadId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Periodo>(e =>
        {
            e.Property(p => p.Clave).HasMaxLength(Periodo.ClaveLength);
            e.HasIndex(p => p.Clave).IsUnique();
        });

        modelBuilder.Entity<Horario>(e =>
        {
            e.Property(h => h.Lugar).HasMaxLength(Horario.LugarMaxLength);
            e.HasIndex(h => new { h.PeriodoId, h.ActividadId });

            e.HasOne(h => h.Periodo).WithMany().HasForeignKey(h => h.PeriodoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(h => h.Actividad).WithMany().HasForeignKey(h => h.ActividadId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(h => h.Modalidad).WithMany().HasForeignKey(h => h.ModalidadId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Sesion>(e =>
        {
            e.HasIndex(s => new { s.HorarioId, s.Fecha }).IsUnique();

            e.HasOne(s => s.Horario)
                .WithMany(h => h.Sesiones)
                .HasForeignKey(s => s.HorarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.RegistradaPor)
                .WithMany()
                .HasForeignKey(s => s.RegistradaPorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DiaSinClases>().Property(d => d.Motivo).HasMaxLength(DiaSinClases.MotivoMaxLength);

        modelBuilder.Entity<Alumno>(e =>
        {
            e.HasKey(a => a.Boleta);
            e.Property(a => a.Boleta).HasMaxLength(10);
            e.Property(a => a.UltimoPeriodo).HasMaxLength(Periodo.ClaveLength);
        });

        modelBuilder.Entity<Asistencia>(e =>
        {
            e.HasIndex(a => new { a.SesionId, a.InscripcionId }).IsUnique();

            e.HasOne(a => a.Sesion)
                .WithMany(s => s.Asistencias)
                .HasForeignKey(a => a.SesionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Inscripcion)
                .WithMany(i => i.Asistencias)
                .HasForeignKey(a => a.InscripcionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
