using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MiESCOM.Clubes.Api.Data;

/// <summary>
/// MySQL no guarda la zona horaria: las fechas se escriben en UTC y, sin esto, al leerlas la API
/// las devolvería sin indicarlo y el navegador las tomaría como hora local (6 horas de más en CDMX).
/// </summary>
public sealed class FechaUtcConverter() : ValueConverter<DateTime, DateTime>(
    fecha => fecha.Kind == DateTimeKind.Local ? fecha.ToUniversalTime() : fecha,
    fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc));
