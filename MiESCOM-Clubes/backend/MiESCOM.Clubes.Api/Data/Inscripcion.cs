namespace MiESCOM.Clubes.Api.Data;

/// <summary>Solicitud de inscripción de un alumno a una actividad (y modalidad opcional).</summary>
public sealed class Inscripcion
{
    public const string EstadoPendiente = "PENDIENTE";
    public const string EstadoCitado = "CITADO";
    public const string EstadoAceptado = "ACEPTADO";
    public const string EstadoCancelada = "CANCELADA";
    /// <summary>Pasó el plazo después de su entrevista sin que lo aceptaran (ver CierreDeCitas).</summary>
    public const string EstadoNoSePresento = "NO_SE_PRESENTO";
    /// <summary>Dejó de asistir y el responsable o la administración confirmó su baja.</summary>
    public const string EstadoBajaPorFaltas = "BAJA_POR_FALTAS";

    /// <summary>Los que ve gestión; las canceladas por el alumno no se muestran.</summary>
    public static readonly string[] EstadosDeGestion =
        [EstadoPendiente, EstadoCitado, EstadoAceptado, EstadoNoSePresento, EstadoBajaPorFaltas];

    public const int CitaLugarMaxLength = 200;
    public const int CitaMensajeMaxLength = 500;

    public int Id { get; set; }
    /// <summary>Los registros son semestrales: cada semestre el alumno vuelve a solicitar.</summary>
    public int PeriodoId { get; set; }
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
    public DateTime? CerradaEn { get; set; }

    /// <summary>
    /// Boleta, semestre, actividad y modalidad mientras la solicitud impide enviar otra igual; null si
    /// el alumno la canceló o no se presentó. Tras una baja por faltas la sigue impidiendo, hasta el
    /// otro semestre. La calcula MySQL y es única, así que vale aunque lleguen dos a la vez.
    /// </summary>
    public string? ClaveVigente { get; private set; }

    /// <summary>Requiere que Actividad esté cargada.</summary>
    public bool PuedeAceptarse =>
        Estado is EstadoCitado or EstadoNoSePresento
        || (Estado == EstadoPendiente && !Actividad.RequiereEntrevista);

    public Periodo Periodo { get; set; } = null!;
    public Actividad Actividad { get; set; } = null!;
    public ActividadModalidad? Modalidad { get; set; }
    public List<Asistencia> Asistencias { get; set; } = [];
}
