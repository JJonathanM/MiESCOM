using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MiESCOM.Clubes.Api.Data;

// El conector de MySQL de Oracle no lee DateOnly ni TimeOnly; en la base son columnas date y time.

public sealed class FechaLocalConverter() : ValueConverter<DateOnly, DateTime>(
    fecha => fecha.ToDateTime(TimeOnly.MinValue),
    valor => DateOnly.FromDateTime(valor));

public sealed class HoraLocalConverter() : ValueConverter<TimeOnly, TimeSpan>(
    hora => hora.ToTimeSpan(),
    valor => TimeOnly.FromTimeSpan(valor));
