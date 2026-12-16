using System.Globalization;
using System.Net;

namespace MiESCOM.Clubes.Api.Email;

/// <summary>Correo que avisa al alumno de su cita a entrevista. El responsable no ve su dirección.</summary>
public static class CorreoCita
{
    private static readonly CultureInfo Mexico = CultureInfo.GetCultureInfo("es-MX");

    /// <param name="fechaHora">En UTC; el correo la dice en la hora de la ESCOM.</param>
    public static EmailMessage Crear(
        string correo,
        string nombre,
        string actividad,
        DateTime fechaHora,
        string lugar,
        string mensaje,
        string url)
    {
        var fecha = HoraEscom.DesdeUtc(fechaHora).ToString("dddd d 'de' MMMM 'de' yyyy, HH:mm 'h'", Mexico);

        var texto = $"""
            Hola, {nombre}:

            Tienes una cita a entrevista para {actividad}.

            Fecha y hora: {fecha}
            Lugar: {lugar}
            {(mensaje == "" ? "" : $"Mensaje: {mensaje}\n")}
            Si no puedes ir, cancela tu solicitud en {url}, en «Mis solicitudes».

            Escuela Superior de Cómputo · Instituto Politécnico Nacional
            """;

        var n = WebUtility.HtmlEncode(nombre);
        var a = WebUtility.HtmlEncode(actividad);
        var f = WebUtility.HtmlEncode(fecha);
        var l = WebUtility.HtmlEncode(lugar);
        var m = WebUtility.HtmlEncode(mensaje);
        var u = WebUtility.HtmlEncode(url);

        var html = $"""
            <!doctype html>
            <html lang="es">
            <body style="margin:0;padding:24px;background:#f5f7f9;font-family:Lato,Arial,sans-serif;color:#333333;">
              <div style="max-width:520px;margin:0 auto;background:#ffffff;border-top:4px solid #006699;border-radius:8px;padding:24px;">
                <h1 style="margin:0 0 16px;font-size:20px;color:#006699;">MiESCOM · Actividades</h1>
                <p>Hola, {n}:</p>
                <p>Tienes una cita a entrevista para <strong>{a}</strong>.</p>
                <p style="background:#e3f1f8;color:#00405f;padding:12px 16px;border-radius:6px;"><strong>{f}</strong><br>{l}</p>
                {(m == "" ? "" : $"<p style=\"white-space:pre-line;\">{m}</p>")}
                <p>Si no puedes ir, cancela tu solicitud en <a href="{u}" style="color:#006699;">{u}</a>, en «Mis solicitudes».</p>
                <p style="color:#55606e;font-size:13px;margin-bottom:0;">Escuela Superior de Cómputo · Instituto Politécnico Nacional</p>
              </div>
            </body>
            </html>
            """;

        return new EmailMessage(correo, nombre, $"Cita a entrevista para {actividad}", texto, html);
    }
}
