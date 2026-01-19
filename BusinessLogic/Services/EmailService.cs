using System.Net;
using System.Net.Mail;
using BusinessLogic.Interfaces;

namespace BusinessLogic.Services;

public class EmailService : IEmailService
{
    private readonly string _smtpServer;
    private readonly int _smtpPort;
    private readonly string _smtpUsername;
    private readonly string _smtpPassword;
    private readonly string _fromEmail;
    private readonly string _fromName;

    public EmailService(
        string smtpServer = "smtp.gmail.com",
        int smtpPort = 587,
        string smtpUsername = "",
        string smtpPassword = "",
        string fromEmail = "",
        string fromName = "JWT Auth System")
    {
        _smtpServer = smtpServer;
        _smtpPort = smtpPort;
        _smtpUsername = smtpUsername;
        _smtpPassword = smtpPassword;
        _fromEmail = fromEmail;
        _fromName = fromName;
    }

    public async Task SendEmailAsync(string to, string subject, string htmlMessage)
    {
        // Если SMTP не настроен, просто логируем и возвращаемся без ошибки
        if (string.IsNullOrEmpty(_fromEmail) || string.IsNullOrEmpty(_smtpUsername))
        {
            Console.WriteLine($"Email не отправлен: SMTP не настроен. Email должен был быть отправлен на {to} с темой '{subject}'");
            return;
        }

        try
        {
            using var message = new MailMessage();
            message.From = new MailAddress(_fromEmail, _fromName);
            message.To.Add(new MailAddress(to));
            message.Subject = subject;
            message.Body = htmlMessage;
            message.IsBodyHtml = true;

            using var client = new SmtpClient(_smtpServer, _smtpPort);
            client.EnableSsl = true;
            client.Credentials = new NetworkCredential(_smtpUsername, _smtpPassword);

            await client.SendMailAsync(message);
            Console.WriteLine($"Email успешно отправлен на {to}");
        }
        catch (Exception ex)
        {
            // В реальном приложении здесь должна быть логировка
            Console.WriteLine($"Ошибка отправки email на {to}: {ex.Message}");
            // Не выбрасываем исключение, чтобы не прерывать процесс регистрации
            // В production приложении здесь нужно логировать в файл/базу
        }
    }
}
