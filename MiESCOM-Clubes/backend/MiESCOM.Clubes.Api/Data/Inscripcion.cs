namespace MiESCOM.Clubes.Api.Data;

/// <summary>Solicitud de inscripción de un alumno a una actividad (y modalidad opcional).</summary>
public sealed class Inscripcion
{
    public const string EstadoPendiente = "PENDIENTE";
    public const string EstadoCitado = "CITADO";
    public const string EstadoAceptado = "ACEPTADO";
    public const string EstadoCancelada = "CANCELADA";

    public int Id { get; set; }
    public int ActividadId { get; set; }
    public int? ModalidadId { get; set; }
    public string Boleta { get; set; } = "";
    /// <summary>Nombre completo obtenido de MiESCOM.Api para que el presidente no consulte la BD principal.</summary>
    public string NombreAlumno { get; set; } = "";
    public string Estado { get; set; } = EstadoPendiente;
    public DateTime SolicitadaEn { get; set; }

    public DateTime? CitaFechaHora { get; set; }
    public string? CitaLugar { get; set; }
    public string? CitaMensaje { get; set; }

    public DateTime? AceptadaEn { get; set; }
    public DateTime? CanceladaEn { get; set; }

    public Actividad Actividad { get; set; } = null!;
    public ActividadModalidad? Modalidad { get; set; }
}
