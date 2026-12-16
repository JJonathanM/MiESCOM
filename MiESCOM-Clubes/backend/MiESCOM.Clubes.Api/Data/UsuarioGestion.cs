namespace MiESCOM.Clubes.Api.Data;

/// <summary>Cuenta del portal de gestión: responsables de una actividad y administración.</summary>
public sealed class UsuarioGestion
{
    public int Id { get; set; }
    public string Correo { get; set; } = "";
    public string Nombre { get; set; } = "";
    /// <summary>"PRESIDENTE", "PROFESOR", "PAE" o "ADMIN".</summary>
    public string Rol { get; set; } = "";
    /// <summary>Actividad de la que es responsable; null para ADMIN.</summary>
    public int? ActividadId { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool Activo { get; set; } = true;
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHasta { get; set; }

    public Actividad? Actividad { get; set; }
}
