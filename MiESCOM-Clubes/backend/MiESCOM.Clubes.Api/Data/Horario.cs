namespace MiESCOM.Clubes.Api.Data;

/// <summary>
/// Día y hora en que se reúne una actividad durante un semestre. De aquí salen las sesiones en las
/// que se pasa lista. No se edita: para cambiarlo se quita y se agrega otro, así las listas ya
/// guardadas conservan el horario que tenían.
/// </summary>
public sealed class Horario
{
    public const int LugarMaxLength = 200;

    public int Id { get; set; }
    public int PeriodoId { get; set; }
    public int ActividadId { get; set; }
    /// <summary>Null si es para toda la actividad.</summary>
    public int? ModalidadId { get; set; }
    /// <summary>1 = lunes … 7 = domingo.</summary>
    public int DiaSemana { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public string Lugar { get; set; } = "";
    /// <summary>Primer día en que cuenta: antes de registrarlo no se esperaba pasar lista.</summary>
    public DateOnly VigenteDesde { get; set; }
    /// <summary>False si se quitó pero ya tenía listas guardadas.</summary>
    public bool Activo { get; set; } = true;

    public Periodo Periodo { get; set; } = null!;
    public Actividad Actividad { get; set; } = null!;
    public ActividadModalidad? Modalidad { get; set; }
    public List<Sesion> Sesiones { get; set; } = [];

    public bool TocaEl(DateOnly fecha, IEnumerable<DiaSinClases> sinClases) =>
        DiaDe(fecha) == DiaSemana
        && fecha >= VigenteDesde
        && fecha <= Periodo.Fin
        && !sinClases.Any(d => d.Desde <= fecha && fecha <= d.Hasta);

    /// <summary>Fechas en que hubo sesión hasta el día indicado, incluido.</summary>
    public IEnumerable<DateOnly> FechasHasta(DateOnly ultimo, IReadOnlyCollection<DiaSinClases> sinClases)
    {
        for (var fecha = VigenteDesde; fecha <= ultimo; fecha = fecha.AddDays(1))
        {
            if (TocaEl(fecha, sinClases))
            {
                yield return fecha;
            }
        }
    }

    /// <summary>Si ese alumno va en la lista: es de la modalidad del horario y ya estaba aceptado ese día.</summary>
    public bool LeToca(Inscripcion aceptada, DateOnly fecha) =>
        (ModalidadId is null || ModalidadId == aceptada.ModalidadId)
        && HoraEscom.FechaDesdeUtc(aceptada.AceptadaEn!.Value) <= fecha;

    public static int DiaDe(DateOnly fecha) => fecha.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fecha.DayOfWeek;
}

/// <summary>
/// Sesión con su lista cerrada: la guardó el responsable o, si terminó la semana sin que lo hiciera,
/// el sistema (ver CierreDeListas). Las que faltan se calculan con el horario.
/// </summary>
public sealed class Sesion
{
    public int Id { get; set; }
    public int HorarioId { get; set; }
    public DateOnly Fecha { get; set; }
    /// <summary>Null si la cerró el sistema, con falta para todos.</summary>
    public int? RegistradaPorId { get; set; }
    public DateTime RegistradaEn { get; set; }
    /// <summary>El responsable indicó que no hubo sesión: no lleva asistencias ni faltas.</summary>
    public bool Suspendida { get; set; }

    public Horario Horario { get; set; } = null!;
    public UsuarioGestion? RegistradaPor { get; set; }
    public List<Asistencia> Asistencias { get; set; } = [];
}

/// <summary>
/// Un renglón por integrante y sesión. Al guardar la lista, quien no se marcó como presente queda
/// con falta.
/// </summary>
public sealed class Asistencia
{
    public int Id { get; set; }
    public int SesionId { get; set; }
    public int InscripcionId { get; set; }
    public bool Presente { get; set; }

    public Sesion Sesion { get; set; } = null!;
    public Inscripcion Inscripcion { get; set; } = null!;
}

/// <param name="FaltasSeguidas">Faltas desde la última vez que asistió.</param>
public sealed record ResumenAsistencia(int Asistencias, int Faltas, int FaltasSeguidas)
{
    /// <summary>Requiere las asistencias con su sesión y su horario.</summary>
    public static ResumenAsistencia De(IReadOnlyCollection<Asistencia> asistencias) => new(
        asistencias.Count(a => a.Presente),
        asistencias.Count(a => !a.Presente),
        asistencias
            .OrderByDescending(a => a.Sesion.Fecha)
            .ThenByDescending(a => a.Sesion.Horario.HoraInicio)
            .TakeWhile(a => !a.Presente)
            .Count());
}
