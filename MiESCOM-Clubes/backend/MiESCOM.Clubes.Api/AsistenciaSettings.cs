namespace MiESCOM.Clubes.Api;

/// <param name="FaltasParaBaja">
/// Faltas seguidas a partir de las cuales se puede dar de baja al alumno. El sistema avisa; el
/// responsable o la administración confirma.
/// </param>
public sealed record AsistenciaSettings(int FaltasParaBaja)
{
    public static AsistenciaSettings FromConfiguration(IConfiguration configuration)
    {
        var faltas = configuration.GetValue("Asistencia:FaltasParaBaja", 5);
        return faltas >= 1
            ? new AsistenciaSettings(faltas)
            : throw new InvalidOperationException("Asistencia:FaltasParaBaja debe ser al menos 1.");
    }
}
