namespace MiESCOM.Clubes.Api;

/// <summary>
/// Fecha y hora de la ESCOM. Los instantes (citas, aceptaciones) se guardan en UTC; los horarios
/// y las fechas de sesión son locales, así que "hoy" debe ser el de México y no el del servidor.
/// </summary>
public static class HoraEscom
{
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    public static DateTime DesdeUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona);

    public static DateOnly FechaDesdeUtc(DateTime utc) => DateOnly.FromDateTime(DesdeUtc(utc));

    public static DateOnly Hoy() => FechaDesdeUtc(DateTime.UtcNow);

    public static DateOnly LunesDe(DateOnly fecha) => fecha.AddDays(1 - Data.Horario.DiaDe(fecha));
}
