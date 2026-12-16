namespace MiESCOM.Clubes.Api;

/// <param name="DiasParaAceptar">
/// Días después de la entrevista para aceptar al alumno. Si no se le acepta en ese plazo, se
/// registra solo que no se presentó.
/// </param>
public sealed record CitasSettings(int DiasParaAceptar)
{
    public static CitasSettings FromConfiguration(IConfiguration configuration)
    {
        var dias = configuration.GetValue("Citas:DiasParaAceptar", 3);
        return dias >= 1
            ? new CitasSettings(dias)
            : throw new InvalidOperationException("Citas:DiasParaAceptar debe ser al menos 1.");
    }
}
