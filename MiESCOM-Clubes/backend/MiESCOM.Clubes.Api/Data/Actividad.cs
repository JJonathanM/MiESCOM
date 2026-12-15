namespace MiESCOM.Clubes.Api.Data;

/// <summary>Actividad cultural o deportiva ofertada por el plantel.</summary>
public sealed class Actividad
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string Nombre { get; set; } = "";
    /// <summary>"deportiva" o "cultural".</summary>
    public string Categoria { get; set; } = "";
    /// <summary>"CLUB" o "TALLER".</summary>
    public string Tipo { get; set; } = "CLUB";
    public string Descripcion { get; set; } = "";
    public bool Activa { get; set; } = true;

    public List<ActividadModalidad> Modalidades { get; set; } = [];
}

/// <summary>Modalidad de una actividad (por ejemplo, Fútbol rápido y Fútbol asociación).</summary>
public sealed class ActividadModalidad
{
    public int Id { get; set; }
    public int ActividadId { get; set; }
    public string Slug { get; set; } = "";
    public string Nombre { get; set; } = "";

    public Actividad Actividad { get; set; } = null!;
}
