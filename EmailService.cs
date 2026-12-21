using EmailModule.BusinessObjects;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;
using MimeKit;
using System.Text.RegularExpressions;
using SmtpClient = MailKit.Net.Smtp.SmtpClient;

namespace EmailModule;

/// <summary>
/// Provides functionalities to send emails using SMTP or Microsoft Graph.
/// </summary>
public class EmailService
{
    private EmailSettings _settings;
    private GraphEmailService _graphService;

    private bool IsGraph => _settings.Provider == EmailProvider.MicrosoftGraph;

    /// <summary>
    /// Initializes a new instance of the EmailService with specified email settings.
    /// </summary>
    /// <param name="settings">The email settings to be used by the service.</param>
    public EmailService(EmailSettings settings)
    {
        _settings = settings;

        if (IsGraph)
        {
            _graphService = new GraphEmailService(settings);
        }
    }

    public MimeMessage CreateMessage(List<MailboxAddress> recipients, string subject, string body)
    {
        return CreateMessage(recipients, subject, body, cc: null, bcc: null);
    }

    /// <summary>
    /// Creates a MIME message with carbon copy recipients.
    /// </summary>
    /// <remarks>
    /// Deliberately a separate overload rather than optional parameters on the three-argument
    /// method: adding optional parameters would change that method's signature and break, at
    /// runtime, consumers already compiled against a previous version of this package.
    /// <para>
    /// In demo mode <paramref name="cc"/> and <paramref name="bcc"/> are dropped and the message
    /// is redirected to the demo recipient.
    /// </para>
    /// </remarks>
    public MimeMessage CreateMessage(List<MailboxAddress> recipients, string subject, string body,
        IEnumerable<MailboxAddress> cc, IEnumerable<MailboxAddress> bcc = null)
    {
        var multipart = new Multipart("mixed");
        return CreateMessage(recipients, subject, body, multipart, cc, bcc);
    }

    public MimeMessage AddPdfAttachement(MimeMessage message, MemoryStream pdfStream, string filename)
    {
        pdfStream.Position = 0;

        var attachment = new MimePart("application", "pdf")
        {
            Content = new MimeContent(pdfStream, ContentEncoding.Default),
            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
            ContentTransferEncoding = ContentEncoding.Base64,
            FileName = filename
        };

        if (message.Body is Multipart multipart)
        {
            multipart.Add(attachment);
        }
        else
        {
            var newMultipart = new Multipart("mixed");
            newMultipart.Add(message.Body);
            newMultipart.Add(attachment);
            message.Body = newMultipart;
        }

        return message;
    }

    /// <summary>
    /// Redirects a message to the demo recipient, dropping every real recipient and every copy.
    /// </summary>
    /// <remarks>
    /// Applied by <see cref="Send(MimeMessage)"/> because that is where the message actually leaves
    /// the process. <see cref="CreateMessage(List{MailboxAddress}, string, string)"/> redirects too,
    /// but a caller is free to hand-build a <see cref="MimeMessage"/> and pass it straight to
    /// <c>Send</c>: without this, such a message would reach real recipients from a demo environment.
    /// Re-applying it to an already redirected message is a no-op.
    /// </remarks>
    public MimeMessage ApplyDemoMode(MimeMessage message)
    {
        if (message is null || !_settings.DemoMode) return message;

        message.To.Clear();
        message.Cc.Clear();
        message.Bcc.Clear();
        message.To.Add(DemoRecipientOrThrow());

        return message;
    }

    /// <summary>
    /// The demo recipient, or an exception if demo mode is on but no recipient is configured.
    /// Failing loudly is deliberate: the alternative is letting the message reach real people.
    /// </summary>
    private MailboxAddress DemoRecipientOrThrow()
    {
        if (string.IsNullOrWhiteSpace(_settings.DemoModeRecipient))
        {
            throw new InvalidOperationException(
                "DemoMode è attivo ma DemoModeRecipient non è configurato: invio interrotto per non raggiungere destinatari reali.");
        }

        return new MailboxAddress("", _settings.DemoModeRecipient);
    }

    public EmailResponse Send(MimeMessage message)
    {
        try
        {
            // La redirezione va applicata qui, dove il messaggio esce davvero: chi costruisce il
            // MimeMessage a mano non passa da CreateMessage e altrimenti bypasserebbe il DemoMode.
            ApplyDemoMode(message);

            // Il messaggio viaggia come MIME grezzo: smontarlo per ricostruirlo nel modello Message
            // di Graph perdeva la parte text/plain (ItemBody ne trasporta una sola) e costringeva a
            // ri-estrarre gli allegati. Così arriva esattamente com'è stato costruito.
            if (IsGraph)
            {
                return _graphService.SendMime(message);
            }

            var result = CheckRecipients(message.To.Mailboxes.ToList());
            if (!result.Success)
            {
                return result;
            }

            SendMessage(message);

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {

            return EmailResponse.ErrorResponse("Errore nell'invio dell'email", ex);
        }
    }

    /// <summary>
    /// Sends an email to a single recipient.
    /// </summary>
    /// <param name="recipient">The email address of the recipient.</param>
    /// <param name="subject">The subject of the email.</param>
    /// <param name="body">The body of the email.</param>
    /// <returns>An EmailResponse indicating the result of the email operation.</returns>
    public EmailResponse Send(string recipient, string subject, string body)
    {
        var recipients = new List<MailboxAddress>() { new MailboxAddress("", recipient) };

        return Send(recipients, subject, body);
    }

    /// <summary>
    /// Sends an email to multiple recipients.
    /// </summary>
    /// <param name="recipients">A list of MailboxAddress representing the recipients.</param>
    /// <param name="subject">The subject of the email.</param>
    /// <param name="body">The body of the email.</param>
    /// <returns>An EmailResponse indicating the result of the email operation.</returns>
    public EmailResponse Send(List<MailboxAddress> recipients, string subject, string body)
    {
        try
        {
            var result = CheckRecipients(recipients);
            if (!result.Success)
            {
                return result;
            }

            // Anche su Graph si passa da CreateMessage: costruire il body lato Graph produceva un
            // ItemBody solo-HTML, senza l'alternativa testuale.
            var message = CreateMessage(recipients, subject, body);

            if (IsGraph)
            {
                return _graphService.SendMime(message);
            }

            SendMessage(message);

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {

            return EmailResponse.ErrorResponse("Errore nell'invio dell'email", ex);
        }
    }

    /// <summary>
    /// Asynchronously sends an email to a single recipient.
    /// </summary>
    /// <param name="recipient">The email address of the recipient.</param>
    /// <param name="subject">The subject of the email.</param>
    /// <param name="body">The body of the email.</param>
    /// <returns>A task that represents the asynchronous send operation. The task result contains an EmailResponse indicating the result of the email operation.</returns>
    public async Task<EmailResponse> SendAsync(string recipient, string subject, string body)
    {
        try
        {
            var result = CheckRecipient(recipient);
            if (!result.Success)
            {
                return result;
            }

            var message = CreateMessage(recipient, subject, body);

            if (IsGraph)
            {
                return await _graphService.SendMimeAsync(message);
            }

            await SendAsync(message);

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {
            return EmailResponse.ErrorResponse("Errore nell'invio dell'email", ex);
        }
    }

    /// <summary>
    /// Sends a test email to a specified recipient to verify email settings.
    /// </summary>
    /// <param name="recipient">The email address of the test recipient.</param>
    /// <returns>An EmailResponse indicating the result of the test email operation.</returns>
    public EmailResponse TestSettings(string recipient)
    {
        try
        {
            if (IsGraph)
                return _graphService.TestSettings(recipient);

            var result = CheckRecipient(recipient);
            if (!result.Success)
            {
                return result;
            }

            var message = CreateMessage(recipient, "Test invio messaggio", "Questa è una prova di invio email con MailKit.");

            SendMessage(message);

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {
            return EmailResponse.ErrorResponse("Errore nell'invio dell'email", ex);
        }
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="recipient"></param>
    /// <returns></returns>
    private EmailResponse CheckRecipient(string recipient)
    {
        if (string.IsNullOrWhiteSpace(recipient))
        {
            return EmailResponse.ErrorResponse("Il destinatario non può essere vuoto");
        }

        if (!Regex.IsMatch(recipient, @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase))
        {
            return EmailResponse.ErrorResponse($"L'indirizzo del destinatario non è un indirizzo valido ({recipient}).");
        }

        return EmailResponse.SuccessResponse();
    }

    /// <summary>
    /// Validates a list of email recipients' addresses.
    /// </summary>
    /// <param name="recipients">A list of MailboxAddress objects representing the recipients' email addresses to validate.</param>
    /// <returns>An EmailResponse indicating the validation result. Returns a success response if all recipients' addresses are valid, otherwise returns an error response with a descriptive message for the first invalid recipient found.</returns>
    private EmailResponse CheckRecipients(List<MailboxAddress> recipients)
    {
        // Check if the list is null or empty
        if (recipients == null || recipients.Count == 0)
        {
            return EmailResponse.ErrorResponse("Il destinatario non può essere vuoto");
        }

        // Validate each recipient in the list
        foreach (var recipient in recipients)
        {
            if (recipient == null || string.IsNullOrWhiteSpace(recipient.Address))
            {
                return EmailResponse.ErrorResponse("One or more recipients are empty or null.");
            }

            if (!Regex.IsMatch(recipient.Address, @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase))
            {
                return EmailResponse.ErrorResponse($"Recipient address is not valid ({recipient.Address}).");
            }
        }

        // If all recipients pass the validation, return a success response
        return EmailResponse.SuccessResponse();
    }


    public List<GraphEmailMessage> GetMessages(int top = 10)
    {
        if (!IsGraph)
            throw new NotSupportedException("La lettura dei messaggi è supportata solo con il provider Microsoft Graph.");

        return _graphService.GetMessages(top);
    }

    public List<GraphEmailMessage> GetUnreadMessages(int top = 5)
    {
        if (!IsGraph)
            throw new NotSupportedException("La lettura dei messaggi è supportata solo con il provider Microsoft Graph.");

        return _graphService.GetUnreadMessages(top);
    }

    #region Private Methods

    /// <summary>
    /// Sends an email message using SMTP synchronously.
    /// </summary>
    /// <param name="message">The MIME message to send.</param>
    private void SendMessage(MimeMessage message)
    {
        using (var client = new SmtpClient())
        {
            client.Connect(_settings.SmtpServer, _settings.SmtpPort, SecureSocketOptions.Auto);
            client.Authenticate(_settings.Username, _settings.Password);
            client.Send(message);
            client.Disconnect(true);
        }

        if (_settings.EnableImap && !string.IsNullOrEmpty(_settings.SentFolder))
        {
            using (var client = new ImapClient())
            {
                client.Connect(_settings.ImapServer, _settings.ImapPort, SecureSocketOptions.Auto);
                client.Authenticate(_settings.Username, _settings.Password);
                var sentFolder = client.GetFolder(_settings.SentFolder);
                sentFolder.Open(FolderAccess.ReadWrite);
                sentFolder.Append(message, MessageFlags.Seen);
                client.Disconnect(true);
            }
        }
    }

    /// <summary>
    /// Sends an email message using SMTP asynchronously.
    /// </summary>
    /// <param name="message">The MIME message to send.</param>
    /// <returns>A task that represents the asynchronous send operation.</returns>
    private async Task SendAsync(MimeMessage message)
    {
        using (var client = new SmtpClient())
        {
            await client.ConnectAsync(_settings.SmtpServer, _settings.SmtpPort, SecureSocketOptions.Auto).ConfigureAwait(false);
            await client.AuthenticateAsync(_settings.Username, _settings.Password).ConfigureAwait(false);
            await client.SendAsync(message).ConfigureAwait(false);
            await client.DisconnectAsync(true).ConfigureAwait(false);
        }

        if (_settings.EnableImap && !string.IsNullOrEmpty(_settings.SentFolder))
        {
            using (var client = new ImapClient())
            {
                await client.ConnectAsync(_settings.ImapServer, _settings.ImapPort, SecureSocketOptions.Auto);
                await client.AuthenticateAsync(_settings.Username, _settings.Password);
                var sentFolder = await client.GetFolderAsync(_settings.SentFolder);
                await sentFolder.OpenAsync(FolderAccess.ReadWrite);
                await sentFolder.AppendAsync(message, MessageFlags.Seen);
                await client.DisconnectAsync(true);
            }
        }
    }

    /// <summary>
    /// Creates a MIME message with the specified recipient, subject, and body.
    /// </summary>
    /// <param name="recipient">The recipient's email address.</param>
    /// <param name="subject">The subject of the email.</param>
    /// <param name="body">The body of the email.</param>
    /// <returns>A MimeMessage object configured with the given parameters.</returns>
    private MimeMessage CreateMessage(string recipent, string subject, string body)
    {
        var recipients = new List<MailboxAddress>() { new MailboxAddress("", recipent) };
        return CreateMessage(recipients, subject, body);
    }

    /// <summary>
    /// Creates a MIME message for sending an email to one or more recipients.
    /// </summary>
    /// <param name="recipients">A list of MailboxAddress objects representing the email addresses of the recipients.</param>
    /// <param name="subject">The subject line of the email.</param>
    /// <param name="body">The text body of the email.</param>
    /// <param name="multipart"></param>
    /// <param name="cc">Carbon copy recipients. Ignored in demo mode.</param>
    /// <param name="bcc">Blind carbon copy recipients. Ignored in demo mode.</param>
    /// <returns>A MimeMessage object configured with the specified recipients, subject, and body.</returns>
    private MimeMessage CreateMessage(List<MailboxAddress> recipients, string subject, string body, Multipart multipart = null,
        IEnumerable<MailboxAddress> cc = null, IEnumerable<MailboxAddress> bcc = null)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.Name, _settings.Username));

        // Check if in demo mode. If so, redirect all emails to the demo recipient.
        // Cc and Bcc are dropped as well: a demo run must not reach anyone but the demo recipient.
        if (_settings.DemoMode)
        {
            message.To.Add(DemoRecipientOrThrow());
        }
        else
        {
            message.To.AddRange(recipients);

            if (cc != null) message.Cc.AddRange(cc);
            if (bcc != null) message.Bcc.AddRange(bcc);
        }

        message.Subject = subject;
        if (multipart != null)
        {
            var htmlBody = EnsureHtmlWrapper(body);
            var plainBody = HtmlToPlainTextConverter.Convert(body);

            var alternative = new Multipart("alternative");
            alternative.Add(new TextPart("plain") { Text = plainBody });
            alternative.Add(new TextPart("html") { Text = htmlBody });

            multipart.Add(alternative);
            message.Body = multipart;
        }
        else
        {
            message.Body = new TextPart("plain") { Text = body };
        }

        return message;
    }

    private static string EnsureHtmlWrapper(string html)
    {
        if (Regex.IsMatch(html, @"<html[\s>]", RegexOptions.IgnoreCase))
            return html;

        var hasBody = Regex.IsMatch(html, @"<body[\s>]", RegexOptions.IgnoreCase);
        if (hasBody)
            return $"<html>{html}</html>";

        return $"<html><body>{html}</body></html>";
    }

    #endregion
}

