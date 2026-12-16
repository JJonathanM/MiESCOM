namespace MiESCOM.Clubes.Api.Data;

/// <summary>Actividad cultural o deportiva ofertada por el plantel.</summary>
public sealed class Actividad
{
    public const string TipoClub = "CLUB";

    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string Nombre { get; set; } = "";
    /// <summary>"deportiva" o "cultural".</summary>
    public string Categoria { get; set; } = "";
    /// <summary>"CLUB" o "TALLER".</summary>
    public string Tipo { get; set; } = TipoClub;
    public string Descripcion { get; set; } = "";
    public bool Activa { get; set; } = true;

    /// <summary>
    /// En los clubes primero se cita a entrevista y después se acepta. En los talleres falta
    /// confirmar si también hay entrevista; mientras tanto se puede aceptar directo.
    /// </summary>
    public bool RequiereEntrevista => Tipo == TipoClub;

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
