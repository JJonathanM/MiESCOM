using Microsoft.EntityFrameworkCore;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>
/// Si el alumno está inscrito en el semestre. Cada semestre MiESCOM recibe el Ultra; está inscrito
/// quien ya tiene ahí su registro del semestre en curso. Sus demás datos se quedan en MiESCOM.
/// </summary>
public sealed class Alumno
{
    public string Boleta { get; set; } = "";
    /// <summary>True (1) si está inscrito en el semestre; false (0) si no.</summary>
    public bool Estatus { get; set; }
    /// <summary>Último periodo con registro en MiESCOM (AAAAN), o null si no tiene ninguno.</summary>
    public string? UltimoPeriodo { get; set; }
    public DateTime ConsultadoEn { get; set; }

    /// <summary>Guarda lo que respondió MiESCOM, aunque dos peticiones lo hagan a la vez.</summary>
    public static async Task GuardarEstatusAsync(
        ClubesDbContext db,
        string boleta,
        string? ultimoPeriodo,
        CancellationToken cancellationToken)
    {
        var semestre = await db.Periodos.AsNoTracking().ActualAsync(cancellationToken);
        if (semestre is null)
        {
            return;
        }

        // AAAAN se ordena igual como texto. Si MiESCOM ya cargó uno posterior, también está inscrito.
        var estatus = string.CompareOrdinal(ultimoPeriodo, semestre.Clave) >= 0;
        var ahora = DateTime.UtcNow;
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO alumno (boleta, estatus, ultimo_periodo, consultado_en)
            VALUES ({boleta}, {estatus}, {ultimoPeriodo}, {ahora}) AS nuevo
            ON DUPLICATE KEY UPDATE
                estatus = nuevo.estatus,
                ultimo_periodo = nuevo.ultimo_periodo,
                consultado_en = nuevo.consultado_en
            """,
            cancellationToken);
    }
}
