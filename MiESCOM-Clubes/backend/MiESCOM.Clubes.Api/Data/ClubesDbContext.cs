using Microsoft.EntityFrameworkCore;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>Base de datos propia del microservicio de Gestión de Clubes y Actividades.</summary>
public sealed class ClubesDbContext(DbContextOptions<ClubesDbContext> options) : DbContext(options)
{
    public const string ConnectionStringName = "MiEscomClubes";

    public DbSet<Actividad> Actividades => Set<Actividad>();
    public DbSet<ActividadModalidad> ActividadesModalidades => Set<ActividadModalidad>();
    public DbSet<UsuarioGestion> UsuariosGestion => Set<UsuarioGestion>();
    public DbSet<Inscripcion> Inscripciones => Set<Inscripcion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Actividad>().ToTable("actividad");
        modelBuilder.Entity<ActividadModalidad>().ToTable("actividad_modalidad");
        modelBuilder.Entity<UsuarioGestion>().ToTable("usuario_gestion");
        modelBuilder.Entity<Inscripcion>().ToTable("inscripcion");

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
            e.Property(i => i.NombreAlumno).HasMaxLength(250);
            e.Property(i => i.Estado).HasMaxLength(20);
            e.Property(i => i.CitaLugar).HasMaxLength(200);
            e.Property(i => i.CitaMensaje).HasMaxLength(500);
            e.HasIndex(i => new { i.Boleta, i.ActividadId, i.ModalidadId });
            e.HasIndex(i => new { i.ActividadId, i.Estado });

            e.HasOne(i => i.Actividad)
                .WithMany()
                .HasForeignKey(i => i.ActividadId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(i => i.Modalidad)
                .WithMany()
                .HasForeignKey(i => i.ModalidadId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
