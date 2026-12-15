namespace MiESCOM.Clubes.Api.Data;

/// <summary>Cuenta del portal de gestión (presidente de club o administración).</summary>
public sealed class UsuarioGestion
{
    public int Id { get; set; }
    public string Correo { get; set; } = "";
    public string Nombre { get; set; } = "";
    /// <summary>"PRESIDENTE" o "ADMIN".</summary>
    public string Rol { get; set; } = "";
    /// <summary>Actividad que administra cuando el rol es PRESIDENTE; null para ADMIN.</summary>
    public int? ActividadId { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool Activo { get; set; } = true;

    public Actividad? Actividad { get; set; }
}
