using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MiESCOM.Clubes.Api.Integracion;

/// <summary>
/// Cliente HTTP hacia MiESCOM.Api (luego apuntará al API Gateway del profesor).
/// Usa POST /api/auth/integracion/token y GET /api/integraciones/{boleta} para obtener el
/// nombre completo, el correo y el último periodo del alumno sin tocar la base de datos principal.
/// </summary>
public sealed class MiEscomClient(
    HttpClient httpClient,
    MiEscomTokenCache tokenCache,
    IConfiguration configuration,
    ILogger<MiEscomClient> logger)
{
    public async Task<RespuestaMiEscom> ObtenerAlumnoAsync(string boleta, CancellationToken cancellationToken)
    {
        var token = await ObtenerTokenAsync(cancellationToken);
        if (token is null)
        {
            return RespuestaMiEscom.SinRespuesta;
        }

        try
        {
            var response = await PedirAlumnoAsync(boleta, token, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // MiESCOM dejó de aceptar el token guardado (por ejemplo, cambió su llave): se pide otro.
                response.Dispose();
                tokenCache.Descartar(token);
                token = await ObtenerTokenAsync(cancellationToken);
                if (token is null)
                {
                    return RespuestaMiEscom.SinRespuesta;
                }
                response = await PedirAlumnoAsync(boleta, token, cancellationToken);
            }

            using var _ = response;
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new RespuestaMiEscom(Respondio: true, Alumno: null);
            }
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "MiESCOM.Api devolvió {Status} al consultar la boleta {Boleta}.",
                    (int)response.StatusCode,
                    boleta);
                return RespuestaMiEscom.SinRespuesta;
            }

            var dto = await response.Content.ReadFromJsonAsync<AlumnoPerfilIntegracionDto>(cancellationToken);
            if (dto is null)
            {
                return RespuestaMiEscom.SinRespuesta;
            }

            var nombreCompleto = string.Join(
                ' ',
                new[] { dto.Nombre, dto.PrimerApellido, dto.SegundoApellido }
                    .Where(parte => !string.IsNullOrWhiteSpace(parte))
                    .Select(parte => parte!.Trim()));

            var correo = !string.IsNullOrWhiteSpace(dto.EmailInstitucional)
                ? dto.EmailInstitucional
                : dto.EmailPersonal;

            return new RespuestaMiEscom(
                Respondio: true,
                new AlumnoIntegracionInfo(nombreCompleto, correo, dto.SituacionAcademica?.Periodo));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "No se pudo consultar a MiESCOM.Api para la boleta {Boleta}.", boleta);
            return RespuestaMiEscom.SinRespuesta;
        }
    }

    private async Task<HttpResponseMessage> PedirAlumnoAsync(string boleta, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/integraciones/{Uri.EscapeDataString(boleta)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await httpClient.SendAsync(request, cancellationToken);
    }

    private async Task<string?> ObtenerTokenAsync(CancellationToken cancellationToken)
    {
        var clientId = configuration["MiEscom:IntegracionClientId"];
        var clientSecret = configuration["MiEscom:IntegracionClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            return null;
        }

        if (tokenCache.Vigente is { } guardado)
        {
            return guardado;
        }

        await tokenCache.Candado.WaitAsync(cancellationToken);
        try
        {
            if (tokenCache.Vigente is { } reciente)
            {
                return reciente;
            }

            using var response = await httpClient.PostAsJsonAsync(
                "/api/auth/integracion/token",
                new { clientId, clientSecret },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("No se pudo autenticar contra MiESCOM.Api ({Status}).", (int)response.StatusCode);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<TokenResponseDto>(cancellationToken);
            if (payload is null || string.IsNullOrWhiteSpace(payload.Token))
            {
                return null;
            }

            tokenCache.Guardar(payload.Token, TimeSpan.FromSeconds(Math.Max(30, payload.ExpiresIn - 30)));
            return payload.Token;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Error al solicitar token de integración a MiESCOM.Api.");
            return null;
        }
        finally
        {
            tokenCache.Candado.Release();
        }
    }

    private sealed record TokenResponseDto(string Token, string TokenType, int ExpiresIn);

    private sealed record AlumnoPerfilIntegracionDto(
        string Boleta,
        string Nombre,
        string PrimerApellido,
        string? SegundoApellido,
        string? EmailInstitucional,
        string? EmailPersonal,
        SituacionAcademicaIntegracionDto? SituacionAcademica);

    private sealed record SituacionAcademicaIntegracionDto(string? Periodo);
}

/// <summary>
/// Token de integración vigente, compartido por todas las peticiones. Va aparte porque MiEscomClient
/// se crea de nuevo en cada petición, y MiESCOM limita cuántos tokens se pueden pedir por minuto.
/// </summary>
public sealed class MiEscomTokenCache
{
    private sealed record Entrada(string Token, DateTime VenceEn);

    private volatile Entrada? actual;

    /// <summary>Evita que varias peticiones pidan un token nuevo al mismo tiempo.</summary>
    public SemaphoreSlim Candado { get; } = new(1, 1);

    public string? Vigente => actual is { } entrada && DateTime.UtcNow < entrada.VenceEn ? entrada.Token : null;

    public void Guardar(string token, TimeSpan vida) => actual = new Entrada(token, DateTime.UtcNow + vida);

    public void Descartar(string token)
    {
        if (actual?.Token == token)
        {
            actual = null;
        }
    }
}

/// <param name="Respondio">False si no se pudo consultar a MiESCOM.</param>
/// <param name="Alumno">Null si MiESCOM no lo tiene o no respondió.</param>
public sealed record RespuestaMiEscom(bool Respondio, AlumnoIntegracionInfo? Alumno)
{
    public static readonly RespuestaMiEscom SinRespuesta = new(Respondio: false, Alumno: null);
}

/// <param name="Periodo">Semestre más reciente con situación académica (AAAAN).</param>
public sealed record AlumnoIntegracionInfo(string NombreCompleto, string? Correo, string? Periodo);
