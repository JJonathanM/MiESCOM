using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MiESCOM.Api.Auth;

namespace MiESCOM.Api.Data;

/// <summary>
/// Carga los alumnos de prueba desde un archivo CSV (solo en desarrollo, en cada arranque).
///
/// - Por defecto: database/datos-prueba.csv del repo, con alumnos INVENTADOS.
/// - Si se configura DatosDePrueba:Archivo (DATOS_PRUEBA_ARCHIVO en .env): ese archivo, que debe
///   vivir FUERA del repo si trae datos reales.
///
/// Formato: la primera línea (que no sea comentario) nombra las columnas; ver Columnas abajo.
/// Solo boleta, primer_apellido y nombre son obligatorias. Las líneas que empiezan con # son
/// comentarios. Los valores con comas van entre comillas ("7CM4, 8CM1"). También se acepta el
/// formato corto sin encabezado: boleta,primer apellido,segundo apellido,nombre,correo.
///
/// El archivo manda: si la boleta ya existe, sus datos se reemplazan por los del archivo (una
/// columna vacía deja el dato vacío). Las cuentas de usuario no se tocan. Las líneas con errores
/// se ignoran y en la bitácora solo aparece su número y la columna, nunca los datos.
/// </summary>
public static class DatosDePrueba
{
    /// <summary>Columnas que se reconocen en el encabezado (en cualquier orden).</summary>
    public static readonly string[] Columnas =
    [
        "boleta", "primer_apellido", "segundo_apellido", "nombre", "correo_institucional", "correo_personal",
        "periodo_ingreso", "curp", "nacionalidad", "telefono", "celular",
        "periodo", "programa_clave", "programa_nombre", "plan", "turno", "inscripcion",
        "semestre_minimo", "semestre_maximo", "tipo_alumno", "periodos_cursados", "promedio", "creditos",
        "creditos_inscritos", "materias_reprobadas", "materias_desfasadas", "materias_cursadas",
        "materias_no_cursadas", "materias_acreditadas", "carga", "carga_inscrita", "grupos", "grupos_recursamiento",
        "correo",
    ];

    private static readonly string[] FormatoCorto = ["boleta", "primer_apellido", "segundo_apellido", "nombre", "correo"];

    public static async Task<int> CargarAsync(
        MiEscomDbContext db, string ruta, ILogger logger, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(ruta))
        {
            logger.LogWarning("No se encontró el archivo de datos de prueba ({Archivo}).", Path.GetFileName(ruta));
            return 0;
        }

        var filas = LeerCsv(ruta);
        if (filas.Count == 0)
        {
            return 0;
        }

        // Con encabezado (primera fila sin boleta) o formato corto de 5 columnas.
        string[] columnas;
        var inicio = 0;
        if (BoletaFormat.IsValid(filas[0].Campos[0]))
        {
            columnas = FormatoCorto;
        }
        else
        {
            columnas = filas[0].Campos.Select(c => c.ToLowerInvariant()).ToArray();
            inicio = 1;
            foreach (var desconocida in columnas.Where(c => !Columnas.Contains(c)))
            {
                logger.LogWarning("Columna desconocida en el archivo de datos de prueba (se ignora): {Columna}.", desconocida);
            }
        }

        var cache = new Catalogos(db);
        var ahora = DateTime.UtcNow;
        var cargados = 0;

        foreach (var (numero, campos) in filas.Skip(inicio))
        {
            if (campos.Length > columnas.Length)
            {
                logger.LogWarning("Línea {Numero} del archivo de datos de prueba ignorada: tiene más valores que columnas.", numero);
                continue;
            }

            var fila = new Fila(columnas, campos);
            try
            {
                var datos = Validar(fila);
                await GuardarAsync(db, cache, datos, ahora, cancellationToken);
                cargados++;
            }
            catch (FormatException ex)
            {
                logger.LogWarning("Línea {Numero} del archivo de datos de prueba ignorada: {Motivo}", numero, ex.Message);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return cargados;
    }

    // ---------- Validación ----------

    private sealed record DatosAlumno(
        string Boleta, string PrimerApellido, string? SegundoApellido, string Nombre,
        string? CorreoInstitucional, string? CorreoPersonal, string? PeriodoIngreso,
        string? Curp, string? Nacionalidad, string? Telefono, string? Celular,
        DatosSituacion? Situacion);

    private sealed record DatosSituacion(
        string Periodo, string? ProgramaClave, string? ProgramaNombre, string? Plan, string? Turno, string? Inscripcion,
        short? SemestreMinimo, short? SemestreMaximo, string? TipoAlumno, short? PeriodosCursados, decimal? Promedio,
        decimal? Creditos, decimal? CreditosInscritos, short? MateriasReprobadas, short? MateriasDesfasadas,
        short? MateriasCursadas, short? MateriasNoCursadas, short? MateriasAcreditadas, string? Carga,
        short? CargaInscrita, string? Grupos, string? GruposRecursamiento);

    private static DatosAlumno Validar(Fila f)
    {
        var boleta = f.Texto("boleta") ?? throw new FormatException("falta la boleta.");
        if (!BoletaFormat.IsValid(boleta))
        {
            throw new FormatException("la boleta debe tener 10 dígitos.");
        }

        var institucional = f.Correo("correo_institucional");
        var personal = f.Correo("correo_personal");
        // Formato corto: un solo correo; es institucional si termina en ipn.mx.
        if (f.Correo("correo") is { } correo)
        {
            if (correo.EndsWith("ipn.mx", StringComparison.OrdinalIgnoreCase)) { institucional ??= correo; } else { personal ??= correo; }
        }

        DatosSituacion? situacion = null;
        if (f.Texto("periodo") is { } periodo)
        {
            if (!(periodo.Length == 5 && periodo.All(char.IsAsciiDigit)))
            {
                throw new FormatException("la columna periodo debe tener el formato AAAAN (por ejemplo, 20271).");
            }
            situacion = new DatosSituacion(
                periodo, f.Texto("programa_clave", 10), f.Texto("programa_nombre", 200), f.Texto("plan", 10),
                f.Texto("turno", 20), f.Texto("inscripcion", 20), f.Entero("semestre_minimo"), f.Entero("semestre_maximo"),
                f.Texto("tipo_alumno", 1), f.Entero("periodos_cursados"), f.Decimal("promedio", 10m),
                f.Decimal("creditos", 9999.99m), f.Decimal("creditos_inscritos", 9999.99m), f.Entero("materias_reprobadas"),
                f.Entero("materias_desfasadas"), f.Entero("materias_cursadas"), f.Entero("materias_no_cursadas"),
                f.Entero("materias_acreditadas"), f.Texto("carga", 50), f.Entero("carga_inscrita"),
                f.Grupos("grupos"), f.Grupos("grupos_recursamiento"));
        }

        var periodoIngreso = f.Texto("periodo_ingreso");
        if (periodoIngreso is not null && !(periodoIngreso.Length == 5 && periodoIngreso.All(char.IsAsciiDigit)))
        {
            throw new FormatException("la columna periodo_ingreso debe tener el formato AAAAN.");
        }

        var curp = f.Texto("curp")?.ToUpperInvariant();
        if (curp is not null && curp.Length != 18)
        {
            throw new FormatException("la columna curp debe tener 18 caracteres.");
        }

        return new DatosAlumno(
            boleta,
            f.Texto("primer_apellido", 100) ?? throw new FormatException("falta primer_apellido."),
            f.Texto("segundo_apellido", 100),
            f.Texto("nombre", 100) ?? throw new FormatException("falta nombre."),
            institucional, personal, periodoIngreso, curp,
            f.Texto("nacionalidad", 50), f.Texto("telefono", 20), f.Texto("celular", 20), situacion);
    }

    // ---------- Guardado ----------

    private static async Task GuardarAsync(MiEscomDbContext db, Catalogos cache, DatosAlumno d, DateTime ahora, CancellationToken ct)
    {
        var alumno = db.Alumnos.Local.FirstOrDefault(a => a.Boleta == d.Boleta)
            ?? await db.Alumnos.Include(a => a.DatosPersonales).FirstOrDefaultAsync(a => a.Boleta == d.Boleta, ct);
        if (alumno is null)
        {
            alumno = new Alumno { Boleta = d.Boleta, CreadoEn = ahora };
            db.Alumnos.Add(alumno);
        }

        alumno.PrimerApellido = d.PrimerApellido;
        alumno.SegundoApellido = d.SegundoApellido;
        alumno.Nombre = d.Nombre;
        alumno.EmailInstitucional = d.CorreoInstitucional;
        alumno.EmailPersonal = d.CorreoPersonal;
        // Se asigna también la llave foránea: poner la navegación en null no basta si no se cargó.
        alumno.PeriodoIngreso = d.PeriodoIngreso is null ? null : await cache.PeriodoAsync(d.PeriodoIngreso, ct);
        if (alumno.PeriodoIngreso is null) { alumno.PeriodoIngresoId = null; }
        alumno.ActualizadoEn = ahora;

        alumno.DatosPersonales ??= new AlumnoDatosPersonales { Boleta = d.Boleta };
        alumno.DatosPersonales.Curp = d.Curp;
        alumno.DatosPersonales.Nacionalidad = d.Nacionalidad;
        alumno.DatosPersonales.Telefono = d.Telefono;
        alumno.DatosPersonales.TelefonoCelular = d.Celular;

        if (d.Situacion is not { } s)
        {
            return;
        }

        var periodo = await cache.PeriodoAsync(s.Periodo, ct);
        var situacion = db.SituacionesAcademicas.Local.FirstOrDefault(x => x.Boleta == d.Boleta && x.PeriodoEscolar == periodo)
            ?? (periodo.Id == 0
                ? null
                : await db.SituacionesAcademicas.FirstOrDefaultAsync(x => x.Boleta == d.Boleta && x.PeriodoEscolarId == periodo.Id, ct));
        if (situacion is null)
        {
            situacion = new SituacionAcademica { Alumno = alumno, PeriodoEscolar = periodo };
            db.SituacionesAcademicas.Add(situacion);
        }

        situacion.ProgramaAcademico = s.ProgramaClave is null ? null : await cache.ProgramaAsync(s.ProgramaClave, s.ProgramaNombre, ct);
        if (situacion.ProgramaAcademico is null) { situacion.ProgramaAcademicoId = null; }
        situacion.Plan = s.Plan is null ? null : await cache.PlanAsync(s.Plan, ct);
        if (situacion.Plan is null) { situacion.PlanId = null; }
        situacion.Turno = s.Turno;
        situacion.TipoInscripcion = s.Inscripcion;
        situacion.SemestreMinimo = s.SemestreMinimo;
        situacion.SemestreMaximo = s.SemestreMaximo;
        situacion.TipoAlumno = s.TipoAlumno;
        situacion.PeriodosCursados = s.PeriodosCursados;
        situacion.Promedio = s.Promedio;
        situacion.CreditosAlumno = s.Creditos;
        situacion.CreditosInscritos = s.CreditosInscritos;
        situacion.MateriasReprobadas = s.MateriasReprobadas;
        situacion.MateriasDesfasadas = s.MateriasDesfasadas;
        situacion.TotalMateriasCursadas = s.MateriasCursadas;
        situacion.MateriasNoCursadas = s.MateriasNoCursadas;
        situacion.TotalMateriasAcreditadas = s.MateriasAcreditadas;
        situacion.Carga = s.Carga;
        situacion.CargaInscrita = s.CargaInscrita;
        situacion.GruposOrdinarios = s.Grupos;
        situacion.GruposRecursamiento = s.GruposRecursamiento;
    }

    /// <summary>Busca o crea periodos, programas y planes, sin duplicarlos dentro de la misma carga.</summary>
    private sealed class Catalogos(MiEscomDbContext db)
    {
        public async Task<PeriodoEscolar> PeriodoAsync(string clave, CancellationToken ct) =>
            db.PeriodosEscolares.Local.FirstOrDefault(p => p.Clave == clave)
            ?? await db.PeriodosEscolares.FirstOrDefaultAsync(p => p.Clave == clave, ct)
            ?? db.PeriodosEscolares.Add(new PeriodoEscolar { Clave = clave }).Entity;

        public async Task<ProgramaAcademico> ProgramaAsync(string clave, string? nombre, CancellationToken ct)
        {
            var programa = db.ProgramasAcademicos.Local.FirstOrDefault(p => p.Clave == clave)
                ?? await db.ProgramasAcademicos.FirstOrDefaultAsync(p => p.Clave == clave, ct)
                ?? db.ProgramasAcademicos.Add(new ProgramaAcademico { Clave = clave, Nombre = nombre ?? clave }).Entity;
            if (nombre is not null)
            {
                programa.Nombre = nombre;
            }
            return programa;
        }

        public async Task<Plan> PlanAsync(string clave, CancellationToken ct) =>
            db.Planes.Local.FirstOrDefault(p => p.Clave == clave)
            ?? await db.Planes.FirstOrDefaultAsync(p => p.Clave == clave, ct)
            ?? db.Planes.Add(new Plan { Clave = clave, Nombre = $"Plan {clave}" }).Entity;
    }

    // ---------- Lectura del CSV ----------

    /// <summary>Valores de una línea, por nombre de columna. Los errores solo mencionan la columna.</summary>
    private sealed class Fila(string[] columnas, string[] campos)
    {
        private string? Valor(string columna)
        {
            var i = Array.IndexOf(columnas, columna);
            if (i < 0 || i >= campos.Length)
            {
                return null;
            }
            var v = campos[i].Trim();
            return v.Length == 0 || v == "-" ? null : v;
        }

        public string? Texto(string columna, int maximo = int.MaxValue)
        {
            var v = Valor(columna);
            return v is not null && v.Length > maximo
                ? throw new FormatException($"la columna {columna} admite máximo {maximo} caracteres.")
                : v;
        }

        public string? Correo(string columna)
        {
            var v = Texto(columna, 254);
            return v is not null && !v.Contains('@') ? throw new FormatException($"la columna {columna} no es un correo.") : v;
        }

        public short? Entero(string columna)
        {
            var v = Valor(columna);
            return v is null ? null
                : short.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? n
                : throw new FormatException($"la columna {columna} debe ser un número entero.");
        }

        public decimal? Decimal(string columna, decimal maximo)
        {
            var v = Valor(columna);
            return v is null ? null
                : decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) && n >= 0 && n <= maximo
                    ? Math.Round(n, 2)
                : throw new FormatException($"la columna {columna} debe ser un número entre 0 y {maximo} (con punto decimal).");
        }

        /// <summary>Grupos separados por comas, punto y coma o espacios: se guardan como "7CM4, 8CM1".</summary>
        public string? Grupos(string columna)
        {
            var v = Valor(columna);
            if (v is null)
            {
                return null;
            }
            var lista = string.Join(", ", v.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            return lista.Length > 200 ? throw new FormatException($"la columna {columna} admite máximo 200 caracteres.") : lista;
        }
    }

    /// <summary>Lee el CSV (UTF-8 o Latin-1), sin líneas vacías ni comentarios (#), respetando comillas.</summary>
    private static List<(int Numero, string[] Campos)> LeerCsv(string ruta)
    {
        var bytes = File.ReadAllBytes(ruta);
        string texto;
        try
        {
            texto = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            texto = Encoding.Latin1.GetString(bytes);
        }

        var filas = new List<(int, string[])>();
        var lineas = texto.TrimStart('﻿').Split(["\r\n", "\n"], StringSplitOptions.None);
        for (var i = 0; i < lineas.Length; i++)
        {
            var linea = lineas[i];
            if (string.IsNullOrWhiteSpace(linea) || linea.TrimStart().StartsWith('#'))
            {
                continue;
            }
            filas.Add((i + 1, SepararCampos(linea)));
        }
        return filas;
    }

    private static string[] SepararCampos(string linea)
    {
        var campos = new List<string>();
        var actual = new StringBuilder();
        var entreComillas = false;
        for (var i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (entreComillas)
            {
                if (c == '"' && i + 1 < linea.Length && linea[i + 1] == '"') { actual.Append('"'); i++; }
                else if (c == '"') { entreComillas = false; }
                else { actual.Append(c); }
            }
            else if (c == '"') { entreComillas = true; }
            else if (c == ',') { campos.Add(actual.ToString().Trim()); actual.Clear(); }
            else { actual.Append(c); }
        }
        campos.Add(actual.ToString().Trim());
        return [.. campos];
    }
}
