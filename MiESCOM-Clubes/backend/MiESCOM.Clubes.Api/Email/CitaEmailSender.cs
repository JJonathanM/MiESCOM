using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace MiESCOM.Clubes.Api.Email;

/// <summary>
/// Envía el correo de cita a entrevista (en desarrollo hacia Mailpit de MiESCOM en el puerto 1025)
/// sin exponer la dirección del alumno al presidente del club.
/// </summary>
public sealed class CitaEmailSender(IConfiguration configuration, ILogger<CitaEmailSender> logger)
{
    public async Task<bool> EnviarCitaAsync(
        string destinatario,
        string nombreAlumno,
        string actividadNombre,
        DateTime fechaHora,
        string lugar,
        string mensaje,
        CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Email:Habilitado", true))
        {
            return false;
        }

        var host = configuration["Email:MailpitHost"] ?? "127.0.0.1";
        var port = configuration.GetValue("Email:MailpitPort", 1025);
        var fromAddress = configuration["Email:FromAddress"] ?? "clubes@escom.local";
        var fromName = configuration["Email:FromName"] ?? "MiESCOM Clubes";

        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(fromName, fromAddress));
        email.To.Add(new MailboxAddress(nombreAlumno, destinatario));
        email.Subject = $"MiESCOM · Cita a entrevista para {actividadNombre}";
        email.Body = new TextPart("plain")
        {
            Text =
                $"Hola, {nombreAlumno}:\n\n" +
                $"Has sido citado(a) a entrevista para tu solicitud en {actividadNombre}.\n\n" +
                $"Fecha y hora: {fechaHora:dd/MM/yyyy HH:mm}\n" +
                $"Lugar: {lugar}\n" +
                (string.IsNullOrWhiteSpace(mensaje) ? "" : $"Mensaje: {mensaje}\n") +
                "\nPuedes consultar el estado de tu solicitud dentro de MiESCOM."
        };

        try
        {
            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(host, port, SecureSocketOptions.None, cancellationToken);
            await smtp.SendAsync(email, cancellationToken);
            await smtp.DisconnectAsync(true, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudo enviar el correo de cita a Mailpit ({Host}:{Port}).", host, port);
            return false;
        }
    }
}
