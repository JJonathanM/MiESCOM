using Microsoft.EntityFrameworkCore;
using MiESCOM.Api.Alumnos;
using MiESCOM.Api.Auth;
using MiESCOM.Api.Data;
using System.Net.Mail;
using System.Security.Claims;
using System.Text.RegularExpressions;
using static MiESCOM.Api.Alumnos.AlumnoEndpoints;

namespace MiESCOM.Api.Integraciones;

/// <summary>
/// Endpoints privados para los sistemas externos del profesor. El frontend no los usa.
/// Exigen un token de integración: POST /api/auth/integracion/token con Integracion:ClientId
/// e Integracion:ClientSecret, y luego el encabezado Authorization: Bearer.
/// </summary>
public static partial class IntegracionEndpoints
{
    public static void MapIntegracionEndpoints(this IEndpointRouteBuilder app)
    {
        var integraciones = app.MapGroup("/api/integraciones").RequireAuthorization(AuthClaims.IntegracionPolicy);

        integraciones.MapPost("/alumnos", GuardarAlumno);
        integraciones.MapGet("/{boleta}", GetPerfilPorBoleta);
    }

    /// <summary>
    /// Agrega un alumno o actualiza el que tenga esa boleta, con sus datos personales.
    /// Responde 201 si lo creó y 200 si lo actualizó. Después, el alumno puede registrarse.
    /// </summary>
    private static async Task<IResult> GuardarAlumno(
        AlumnoIntegracionRequest request,
        MiEscomDbContext db,
        CancellationToken cancellationToken)
    {
        var errores = Validar(request);
        if (errores.Count > 0)
        {
            return Results.ValidationProblem(errores);
        }

        var boleta = request.Boleta!;
        var ahora = DateTime.UtcNow;

        int? periodoIngresoId = null;
        if (!string.IsNullOrWhiteSpace(request.PeriodoIngreso))
        {
            var periodo = await db.PeriodosEscolares
                .FirstOrDefaultAsync(p => p.Clave == request.PeriodoIngreso, cancellationToken);
            if (periodo is null)
            {
                periodo = new PeriodoEscolar { Clave = request.PeriodoIngreso };
                db.PeriodosEscolares.Add(periodo);
                await db.SaveChangesAsync(cancellationToken);
            }
            periodoIngresoId = periodo.Id;
        }

        var alumno = await db.Alumnos
            .Include(a => a.DatosPersonales)
            .FirstOrDefaultAsync(a => a.Boleta == boleta, cancellationToken);

        var creado = alumno is null;
        if (alumno is null)
        {
            alumno = new Alumno { Boleta = boleta, CreadoEn = ahora };
            db.Alumnos.Add(alumno);
        }

        alumno.PreBoleta = Limpio(request.PreBoleta);
        alumno.Nombre = request.Nombre!.Trim();
        alumno.PrimerApellido = request.PrimerApellido!.Trim();
        alumno.SegundoApellido = Limpio(request.SegundoApellido);
        alumno.EmailInstitucional = Limpio(request.EmailInstitucional);
        alumno.EmailPersonal = Limpio(request.EmailPersonal);
        alumno.PeriodoIngresoId = periodoIngresoId;
        alumno.ActualizadoEn = ahora;

        alumno.DatosPersonales ??= new AlumnoDatosPersonales { Boleta = boleta };
        alumno.DatosPersonales.Curp = Limpio(request.Curp)?.ToUpperInvariant();
        alumno.DatosPersonales.Nacionalidad = Limpio(request.Nacionalidad);
        alumno.DatosPersonales.Telefono = Limpio(request.Telefono);
        alumno.DatosPersonales.TelefonoCelular = Limpio(request.TelefonoCelular);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // La CURP o la pre-boleta ya pertenecen a otro alumno (son únicas).
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: "La CURP o la pre-boleta ya pertenecen a otro alumno.");
        }

        var respuesta = new AlumnoIntegracionResponse(boleta, creado);
        return creado ? Results.Created($"/api/integraciones/alumnos/{boleta}", respuesta) : Results.Ok(respuesta);
    }


    /// <summary>
    /// Datos de un alumno por su boleta. Solo el propio alumno puede consultarlos: cualquier otra
    /// boleta responde 403, aunque exista.
    /// </summary>
    private static Task<IResult> GetPerfilPorBoleta(
        string boleta,
        MiEscomDbContext db,
        CancellationToken cancellationToken) =>
        PerfilAsync(boleta, db, cancellationToken);

    /// <summary>Datos del alumno y su situación académica más reciente.</summary>
    private static async Task<IResult> PerfilAsync(
        string boleta,
        MiEscomDbContext db,
        CancellationToken cancellationToken)
    {
        var alumno = await db.Alumnos
            .AsNoTracking()
            .Include(a => a.PeriodoIngreso)
            .Include(a => a.DatosPersonales)
            .FirstOrDefaultAsync(a => a.Boleta == boleta, cancellationToken);

        if (alumno is null)
        {
            return Results.NotFound();
        }

        var situacion = await db.SituacionesAcademicas
            .AsNoTracking()
            .Include(s => s.PeriodoEscolar)
            .Include(s => s.ProgramaAcademico)
            .Include(s => s.Plan)
            .Where(s => s.Boleta == boleta)
            .OrderByDescending(s => s.PeriodoEscolar.Clave)
            .FirstOrDefaultAsync(cancellationToken);

        var curp = alumno.DatosPersonales?.Curp;

        return Results.Ok(new AlumnoPerfilResponse(
            Boleta: alumno.Boleta,
            Nombre: alumno.Nombre,
            PrimerApellido: alumno.PrimerApellido,
            SegundoApellido: alumno.SegundoApellido,
            EmailInstitucional: alumno.EmailInstitucional,
            EmailPersonal: alumno.EmailPersonal,
            PeriodoIngreso: alumno.PeriodoIngreso?.Clave,
            DatosPersonales: new DatosPersonalesDto(
                Curp: curp,
                FechaNacimiento: Curp.FechaNacimiento(curp),
                Sexo: Curp.Sexo(curp),
                Nacionalidad: alumno.DatosPersonales?.Nacionalidad,
                Telefono: alumno.DatosPersonales?.Telefono,
                TelefonoCelular: alumno.DatosPersonales?.TelefonoCelular),
            SituacionAcademica: situacion is null ? null : new SituacionAcademicaDto(
                Periodo: situacion.PeriodoEscolar.Clave,
                ProgramaAcademico: situacion.ProgramaAcademico?.Nombre,
                Plan: situacion.Plan?.Clave,
                Turno: situacion.Turno,
                TipoInscripcion: situacion.TipoInscripcion,
                SemestreMinimo: situacion.SemestreMinimo,
                SemestreMaximo: situacion.SemestreMaximo,
                PeriodosCursados: situacion.PeriodosCursados,
                Promedio: situacion.Promedio,
                CreditosAlumno: situacion.CreditosAlumno,
                CreditosInscritos: situacion.CreditosInscritos,
                Carga: situacion.Carga,
                GruposOrdinarios: SplitGroups(situacion.GruposOrdinarios),
                GruposRecursamiento: SplitGroups(situacion.GruposRecursamiento))));
    }

    private static string[] SplitGroups(string? grupos) =>
       string.IsNullOrWhiteSpace(grupos)
           ? []
           : grupos.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static Dictionary<string, string[]> Validar(AlumnoIntegracionRequest r)
    {
        var errores = new Dictionary<string, string[]>();
        void Error(string campo, string mensaje) => errores[campo] = [mensaje];

        if (!BoletaFormat.IsValid(r.Boleta))
        {
            Error("boleta", $"La boleta debe tener {BoletaFormat.Length} dígitos.");
        }
        if (string.IsNullOrWhiteSpace(r.Nombre) || r.Nombre.Trim().Length > 100)
        {
            Error("nombre", "El nombre es obligatorio (máximo 100 caracteres).");
        }
        if (string.IsNullOrWhiteSpace(r.PrimerApellido) || r.PrimerApellido.Trim().Length > 100)
        {
            Error("primerApellido", "El primer apellido es obligatorio (máximo 100 caracteres).");
        }
        if (Limpio(r.SegundoApellido) is { Length: > 100 })
        {
            Error("segundoApellido", "El segundo apellido admite máximo 100 caracteres.");
        }
        if (Limpio(r.PreBoleta) is { Length: > 10 })
        {
            Error("preBoleta", "La pre-boleta admite máximo 10 caracteres.");
        }
        if (Limpio(r.EmailInstitucional) is { } institucional && !EsCorreo(institucional))
        {
            Error("emailInstitucional", "El correo institucional no es válido.");
        }
        if (Limpio(r.EmailPersonal) is { } personal && !EsCorreo(personal))
        {
            Error("emailPersonal", "El correo personal no es válido.");
        }
        if (Limpio(r.PeriodoIngreso) is { } periodo && !PeriodoRegex().IsMatch(periodo))
        {
            Error("periodoIngreso", "El periodo debe tener el formato AAAAN, por ejemplo 20271.");
        }
        if (Limpio(r.Curp) is { } curp && !CurpRegex().IsMatch(curp.ToUpperInvariant()))
        {
            Error("curp", "La CURP debe tener 18 caracteres con el formato oficial.");
        }
        if (Limpio(r.Nacionalidad) is { Length: > 50 })
        {
            Error("nacionalidad", "La nacionalidad admite máximo 50 caracteres.");
        }
        if (Limpio(r.Telefono) is { Length: > 20 })
        {
            Error("telefono", "El teléfono admite máximo 20 caracteres.");
        }
        if (Limpio(r.TelefonoCelular) is { Length: > 20 })
        {
            Error("telefonoCelular", "El celular admite máximo 20 caracteres.");
        }
        return errores;
    }

    private static string? Limpio(string? valor) =>
        string.IsNullOrWhiteSpace(valor) || valor.Trim() == "-" ? null : valor.Trim();

    private static bool EsCorreo(string valor) =>
        valor.Length <= 254 && MailAddress.TryCreate(valor, out var address) && address.Address == valor;

    [GeneratedRegex(@"^\d{5}$")]
    private static partial Regex PeriodoRegex();

    // Estructura de la CURP: 4 letras, fecha AAMMDD, sexo (H, M o X), entidad (2 letras),
    // 3 consonantes, un carácter para el siglo y un dígito verificador.
    [GeneratedRegex(@"^[A-Z]{4}\d{6}[HMX][A-Z]{5}[A-Z\d]\d$")]
    private static partial Regex CurpRegex();

    public sealed record AlumnoIntegracionRequest(
        string? Boleta,
        string? Nombre,
        string? PrimerApellido,
        string? SegundoApellido,
        string? PreBoleta,
        string? EmailInstitucional,
        string? EmailPersonal,
        string? PeriodoIngreso,
        string? Curp,
        string? Nacionalidad,
        string? Telefono,
        string? TelefonoCelular);

    public sealed record AlumnoIntegracionResponse(string Boleta, bool Creado);
}
