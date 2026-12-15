using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MiESCOM.Clubes.Api.Integracion;

/// <summary>
/// Cliente HTTP hacia MiESCOM.Api (luego apuntará al API Gateway del profesor).
/// Usa POST /api/auth/integracion/token y GET /api/integraciones/{boleta} para obtener el
/// nombre completo y el correo del alumno sin tocar la base de datos principal.
/// </summary>
public sealed class MiEscomClient(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<MiEscomClient> logger)
{
    private readonly SemaphoreSlim tokenLock = new(1, 1);
    private string? cachedToken;
    private DateTime tokenExpiresAtUtc = DateTime.MinValue;

    public async Task<AlumnoIntegracionInfo?> ObtenerAlumnoAsync(string boleta, CancellationToken cancellationToken)
    {
        var token = await ObtenerTokenAsync(cancellationToken);
        if (token is null)
        {
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/integraciones/{Uri.EscapeDataString(boleta)}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "MiESCOM.Api devolvió {Status} al consultar la boleta {Boleta}.",
                    (int)response.StatusCode,
                    boleta);
                return null;
            }

            var dto = await response.Content.ReadFromJsonAsync<AlumnoPerfilIntegracionDto>(cancellationToken);
            if (dto is null)
            {
                return null;
            }

            var nombreCompleto = string.Join(
                ' ',
                new[] { dto.Nombre, dto.PrimerApellido, dto.SegundoApellido }
                    .Where(parte => !string.IsNullOrWhiteSpace(parte))
                    .Select(parte => parte!.Trim()));

            var correo = !string.IsNullOrWhiteSpace(dto.EmailInstitucional)
                ? dto.EmailInstitucional
                : dto.EmailPersonal;

            return new AlumnoIntegracionInfo(nombreCompleto, correo);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudo consultar a MiESCOM.Api para la boleta {Boleta}.", boleta);
            return null;
        }
    }

    private async Task<string?> ObtenerTokenAsync(CancellationToken cancellationToken)
    {
        var clientId = configuration["MiEscom:IntegracionClientId"];
        var clientSecret = configuration["MiEscom:IntegracionClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            return null;
        }

        if (cachedToken is not null && DateTime.UtcNow < tokenExpiresAtUtc)
        {
            return cachedToken;
        }

        await tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (cachedToken is not null && DateTime.UtcNow < tokenExpiresAtUtc)
            {
                return cachedToken;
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

            cachedToken = payload.Token;
            var vida = Math.Max(30, payload.ExpiresIn - 30);
            tokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(vida);
            return cachedToken;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Error al solicitar token de integración a MiESCOM.Api.");
            return null;
        }
        finally
        {
            tokenLock.Release();
        }
    }

    private sealed record TokenResponseDto(string Token, string TokenType, int ExpiresIn);

    private sealed record AlumnoPerfilIntegracionDto(
        string Boleta,
        string Nombre,
        string PrimerApellido,
        string? SegundoApellido,
        string? EmailInstitucional,
        string? EmailPersonal);
}

public sealed record AlumnoIntegracionInfo(string NombreCompleto, string? Correo);
