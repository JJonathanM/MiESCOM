namespace MiESCOM.Clubes.Api.Data;

/// <summary>Vacaciones, días festivos o suspensiones de todo el plantel: ese día no hay sesiones.</summary>
public sealed class DiaSinClases
{
    public const int MotivoMaxLength = 100;

    public int Id { get; set; }
    public DateOnly Desde { get; set; }
    /// <summary>Incluido. Es igual a Desde si es un solo día.</summary>
    public DateOnly Hasta { get; set; }
    public string Motivo { get; set; } = "";
}
