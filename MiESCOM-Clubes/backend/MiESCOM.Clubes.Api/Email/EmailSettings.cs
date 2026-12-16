using MailKit.Security;

namespace MiESCOM.Clubes.Api.Email;

/// <summary>Por dónde salen los correos (Email:Proveedor).</summary>
public enum EmailProvider
{
    /// <summary>Solo desarrollo: Mailpit de docker-compose los atrapa y los muestra en http://localhost:8025.</summary>
    Mailpit,

    /// <summary>API institucional de la ESCOM (https://innova.escom.ipn.mx/service/msmail).</summary>
    MSMail,

    /// <summary>Cualquier servidor SMTP (Email:Host, Port, Security, User, Password, FromAddress).</summary>
    Smtp,
}

public sealed record SmtpOptions(
    string Host,
    int Port,
    SecureSocketOptions Security,
    string? User,
    string? Password,
    string FromAddress,
    string FromName);

/// <summary>Credenciales de la API MSMail, las mismas de MiESCOM. Van fuera del repo.</summary>
public sealed record MSMailOptions(Uri BaseUrl, string Id, string Name, string Code);

/// <summary>
/// Configuración del correo, con las mismas opciones que MiESCOM. En desarrollo, si no se indica Email:Proveedor, se usa Mailpit.
/// Para usar la API institucional: Email:Proveedor = MSMail y las credenciales MSMail:Id,
/// MSMail:Name y MSMail:Code. Con los scripts salen de EMAIL_PROVEEDOR y MSMAIL_* en el .env.
/// </summary>
public sealed record EmailSettings(EmailProvider Provider, string LoginUrl, SmtpOptions? Smtp, MSMailOptions? MSMail)
{
    private const string DefaultMSMailUrl = "https://innova.escom.ipn.mx/service/msmail";

    public static EmailSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        var email = configuration.GetSection("Email");
        var provider = ResolveProvider(email, environment);

        var loginUrl = email["LoginUrl"]
            ?? (environment.IsDevelopment()
                ? "http://localhost:5174"
                : throw new InvalidOperationException("Falta Email:LoginUrl (dirección de la página que va en los correos)."));

        return provider switch
        {
            EmailProvider.Mailpit => new EmailSettings(provider, loginUrl, new SmtpOptions(
                Host: "127.0.0.1",
                Port: email.GetValue("MailpitPort", 1025),
                Security: SecureSocketOptions.None,
                User: null,
                Password: null,
                FromAddress: email["FromAddress"] ?? "actividades@miescom.local",
                FromName: email["FromName"] ?? "MiESCOM"), null),

            EmailProvider.Smtp => new EmailSettings(provider, loginUrl, new SmtpOptions(
                Host: Required(email, "Host"),
                Port: email.GetValue("Port", 587),
                Security: email.GetValue("Security", SecureSocketOptions.StartTls),
                User: email["User"],
                Password: email["Password"],
                FromAddress: Required(email, "FromAddress"),
                FromName: email["FromName"] ?? "MiESCOM"), null),

            _ => new EmailSettings(provider, loginUrl, null, MSMailFrom(configuration.GetSection("MSMail"))),
        };
    }

    private static EmailProvider ResolveProvider(IConfigurationSection email, IHostEnvironment environment)
    {
        var text = email["Proveedor"];
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (!Enum.TryParse<EmailProvider>(text, ignoreCase: true, out var parsed))
            {
                throw new InvalidOperationException("Email:Proveedor debe ser Mailpit, MSMail o Smtp.");
            }
            if (parsed == EmailProvider.Mailpit && !environment.IsDevelopment())
            {
                throw new InvalidOperationException("Mailpit solo se puede usar en desarrollo.");
            }
            return parsed;
        }

        // Compatibilidad: si hay un servidor SMTP configurado, se usa.
        if (!string.IsNullOrWhiteSpace(email["Host"]))
        {
            return EmailProvider.Smtp;
        }

        return environment.IsDevelopment()
            ? EmailProvider.Mailpit
            : throw new InvalidOperationException(
                "Falta configurar el correo (Email:Proveedor = MSMail o Smtp) para avisar de las citas.");
    }

    private static MSMailOptions MSMailFrom(IConfigurationSection section)
    {
        var faltan = new[] { "Id", "Name", "Code" }.Where(k => string.IsNullOrWhiteSpace(section[k])).ToArray();
        if (faltan.Length > 0)
        {
            throw new InvalidOperationException(
                $"Email:Proveedor es MSMail, pero faltan las credenciales {string.Join(", ", faltan.Select(k => "MSMail:" + k))}. " +
                "Con los scripts van en el .env de MiESCOM.");
        }

        var baseUrl = section["BaseUrl"] ?? DefaultMSMailUrl;
        return new MSMailOptions(new Uri(baseUrl.TrimEnd('/') + "/"), section["Id"]!, section["Name"]!, section["Code"]!);
    }

    private static string Required(IConfigurationSection section, string key) =>
        section[key] ?? throw new InvalidOperationException($"Falta Email:{key}.");
}
