using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MiESCOM.Clubes.Api.Email;

/// <summary>
/// Envía correos con la API institucional MSMail de la ESCOM (guía técnica v1.0, 27 oct 2026):
/// 1. POST {BaseUrl}/auth con { ID, Name, Code } → { token }.
/// 2. POST {BaseUrl}/SendSimple con Authorization: Bearer y { isHTTP, subject, body, to }.
/// El token se reutiliza hasta poco antes de vencer; si el servicio responde 401, se pide uno nuevo
/// y se reintenta una vez. Las credenciales nunca se escriben en la bitácora.
/// </summary>
public sealed class MSMailEmailSender(IHttpClientFactory httpClientFactory, EmailSettings settings, ILogger<MSMailEmailSender> logger)
    : IEmailSender
{
    public const string HttpClientName = "MSMail";

    // Si el token no trae fecha de vencimiento, se renueva cada 30 minutos.
    private static readonly TimeSpan DefaultTokenLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(1);

    private readonly MSMailOptions options = settings.MSMail
        ?? throw new InvalidOperationException("Falta la configuración de MSMail.");
    private readonly SemaphoreSlim tokenLock = new(1, 1);
    private string? token;
    private DateTime tokenExpiresAt;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);

        var response = await SendSimpleAsync(client, message, await GetTokenAsync(client, false, cancellationToken), cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            // El token pudo vencer o revocarse: se pide otro y se reintenta una vez.
            response.Dispose();
            response = await SendSimpleAsync(client, message, await GetTokenAsync(client, true, cancellationToken), cancellationToken);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"MSMail respondió {(int)response.StatusCode} al enviar el correo.", null, response.StatusCode);
            }
        }
    }

    private Task<HttpResponseMessage> SendSimpleAsync(
        HttpClient client, EmailMessage message, string bearer, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "SendSimple")
        {
            Content = JsonContent.Create(new JsonObject
            {
                ["isHTTP"] = true,
                ["subject"] = message.Subject,
                ["body"] = message.HtmlBody,
                ["to"] = message.ToAddress,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client.SendAsync(request, cancellationToken);
    }

    private async Task<string> GetTokenAsync(HttpClient client, bool forceRenew, CancellationToken cancellationToken)
    {
        await tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (!forceRenew && token is not null && DateTime.UtcNow < tokenExpiresAt - RenewBefore)
            {
                return token;
            }

            // El tipo de ID está "por confirmar" en la guía: se envía como número si lo es.
            JsonNode id = int.TryParse(options.Id, out var numericId) ? numericId : options.Id;
            using var request = new HttpRequestMessage(HttpMethod.Post, "auth")
            {
                Content = JsonContent.Create(new JsonObject { ["ID"] = id, ["Name"] = options.Name, ["Code"] = options.Code }),
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"MSMail rechazó la autenticación ({(int)response.StatusCode}). Revisa MSMail:Id, MSMail:Name y MSMail:Code.",
                    null,
                    response.StatusCode);
            }

            var body = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);
            var nuevo = body?["token"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(nuevo))
            {
                throw new HttpRequestException("MSMail no devolvió un token.");
            }

            token = nuevo;
            tokenExpiresAt = ExpirationOf(nuevo) ?? DateTime.UtcNow + DefaultTokenLifetime;
            logger.LogInformation("Token de MSMail obtenido; vence {Vence:u}.", tokenExpiresAt);
            return token;
        }
        finally
        {
            tokenLock.Release();
        }
    }

    /// <summary>Lee el campo exp del JWT (sin validarlo: solo para saber cuándo renovarlo).</summary>
    private static DateTime? ExpirationOf(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2)
            {
                return null;
            }
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var json = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            return json.RootElement.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var seconds)
                ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
                : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }
}
