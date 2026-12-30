using System.Net;
using System.Net.Mail;

namespace KadroGol.Api;

public interface IVerificationMail
{
    Task SendAsync(string email, string code, CancellationToken cancellationToken);
}

public sealed class MailDeliveryException(Exception inner) : Exception("Doğrulama e-postası gönderilemedi.", inner);

public sealed class VerificationMail(IConfiguration config, IWebHostEnvironment environment,
    ILogger<VerificationMail> logger) : IVerificationMail
{
    public async Task SendAsync(string email, string code, CancellationToken cancellationToken)
    {
        try
        {
            var local = environment.IsDevelopment() && config.GetValue<bool>("Mail:LocalOutbox")
                && string.IsNullOrWhiteSpace(config["Mail:Host"]);
            using var smtp = new SmtpClient();
            if (local)
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KadroGol", "Mail");
                Directory.CreateDirectory(folder);
                smtp.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                smtp.PickupDirectoryLocation = folder;
                logger.LogInformation("Yerel doğrulama e-postası klasörü {Folder}", folder);
            }
            else
            {
                smtp.Host = Required("Host");
                smtp.Port = config.GetValue("Mail:Port", 587);
                smtp.EnableSsl = true;
                smtp.Credentials = new NetworkCredential(Required("Username"), Required("Password"));
            }
            using var message = new MailMessage(local ? "test@kadrogol.invalid" : Required("From"), email)
            {
                Subject = "KadroGol kayıt doğrulama kodun",
                Body = $"KadroGol doğrulama kodun: {code}\n\nKod 10 dakika geçerlidir. Kimseyle paylaşma. Kaydı sen başlatmadıysan bu mesajı yok sayabilirsin."
            };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await smtp.SendMailAsync(message, timeout.Token);
        }
        catch (Exception ex) when (ex is SmtpException or IOException or InvalidOperationException
            or ArgumentException or FormatException or UnauthorizedAccessException
            || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Kayıt doğrulama e-postası gönderilemedi.");
            throw new MailDeliveryException(ex);
        }
    }

    private string Required(string key) => !string.IsNullOrWhiteSpace(config["Mail:" + key])
        ? config["Mail:" + key]!
        : throw new InvalidOperationException($"Mail:{key} ayarı eksik.");
}
