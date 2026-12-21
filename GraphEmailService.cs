using System.Text;
using Azure.Identity;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;
using Microsoft.Graph.Models.ODataErrors;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Serialization;
using MimeKit;

using EmailSettings = EmailModule.BusinessObjects.EmailSettings;

namespace EmailModule;

public class GraphEmailService
{
    private readonly EmailSettings _settings;
    private readonly GraphServiceClient _graphClient;

    public GraphEmailService(EmailSettings settings)
        : this(settings, BuildClient(settings))
    {
    }

    /// <summary>
    /// Overload con client iniettabile: il costruttore principale crea da sé un
    /// <see cref="GraphServiceClient"/> su <see cref="ClientSecretCredential"/>, il che rende
    /// impossibile esercitare l'invio senza un tenant reale.
    /// </summary>
    public GraphEmailService(EmailSettings settings, GraphServiceClient graphClient)
    {
        _settings = settings;
        _graphClient = graphClient;
    }

    private static GraphServiceClient BuildClient(EmailSettings settings)
    {
        var credential = new ClientSecretCredential(
            settings.GraphTenantId,
            settings.GraphClientId,
            settings.GraphClientSecret);

        return new GraphServiceClient(credential);
    }

    public EmailResponse Send(string recipient, string subject, string body)
    {
        return Send(new List<string> { recipient }, subject, body);
    }

    /// <summary>
    /// Sends a <see cref="MimeMessage"/> as-is, preserving its MIME structure.
    /// </summary>
    /// <remarks>
    /// The Graph <c>Message</c> resource carries a single <c>ItemBody</c> (either Html or Text),
    /// so it cannot express a <c>multipart/alternative</c>: going through it silently discards the
    /// plain-text alternative. The only way to preserve the message as built is to post the raw
    /// RFC 5322 content, base64-encoded, with <c>Content-Type: text/plain</c>.
    /// <para>
    /// Built by hand because the v5 SDK exposes no typed path for MIME payloads. Like the JSON
    /// path, this saves the message to Sent Items.
    /// </para>
    /// <para>
    /// Demo mode is NOT applied here: <see cref="EmailService.Send(MimeMessage)"/> already
    /// redirected the message before handing it over.
    /// </para>
    /// </remarks>
    public EmailResponse SendMime(MimeMessage message)
        => SendMimeAsync(message).GetAwaiter().GetResult();

    /// <inheritdoc cref="SendMime"/>
    public async Task<EmailResponse> SendMimeAsync(MimeMessage message)
    {
        try
        {
            var requestInfo = new RequestInformation
            {
                HttpMethod = Method.POST,
                URI = new Uri($"{_graphClient.RequestAdapter.BaseUrl}/users/{Uri.EscapeDataString(_settings.GraphSenderEmail)}/sendMail"),
            };

            requestInfo.Headers.Add("Content-Type", "text/plain");
            requestInfo.Content = new MemoryStream(Encoding.ASCII.GetBytes(ToBase64Mime(message)));

            // ConfigureAwait(false) non e' opzionale: SendMime blocca su GetAwaiter().GetResult(),
            // e i chiamanti (XAF/Blazor Server) hanno un SynchronizationContext. Senza, la
            // continuazione verrebbe accodata su quel contesto, che il blocco tiene occupato: la
            // richiesta HTTP parte e la mail arriva, ma Send non ritorna mai.
            await _graphClient.RequestAdapter
                .SendNoContentAsync(requestInfo, GraphErrorMapping)
                .ConfigureAwait(false);

            return EmailResponse.SuccessResponse();
        }
        catch (ODataError odata)
        {
            // Senza la mappatura, Kiota solleverebbe una ApiException con un messaggio generico:
            // qui emergono il codice e la descrizione di Graph (es. ErrorMimeContentInvalidBase64String).
            var code = odata.Error?.Code ?? "sconosciuto";
            var detail = odata.Error?.Message ?? odata.Message;

            return EmailResponse.ErrorResponse($"Graph ha rifiutato il MIME [{code}]: {detail}", odata);
        }
        catch (Exception ex)
        {
            return EmailResponse.ErrorResponse("Errore nell'invio dell'email via Graph (MIME)", ex);
        }
    }

    /// <summary>
    /// Fa deserializzare a Kiota il corpo dell'errore di Graph in un <see cref="ODataError"/>,
    /// invece di sollevare una ApiException priva di dettagli.
    /// </summary>
    private static readonly Dictionary<string, ParsableFactory<IParsable>> GraphErrorMapping = new()
    {
        { "XXX", ODataError.CreateFromDiscriminatorValue },
    };

    /// <summary>
    /// Serializes the message to RFC 5322 and encodes it in base64, as Graph expects.
    /// Public so it can be tested without a tenant: it is the only deterministic part of the
    /// MIME send path.
    /// </summary>
    /// <remarks>
    /// <see cref="MimeMessage.Prepare(EncodingConstraint)"/> con <see cref="EncodingConstraint.SevenBit"/>
    /// è necessario: il contenuto è italiano (accenti, trattini lunghi) e senza vincolo MimeKit
    /// emette i corpi in 8-bit, senza dichiarare un Content-Transfer-Encoding. RFC 5322 è a 7 bit
    /// e Graph rifiuta o corrompe payload non conformi. Prepare sceglie quoted-printable o base64
    /// per le parti che ne hanno bisogno.
    /// </remarks>
    public static string ToBase64Mime(MimeMessage message)
    {
        message.Prepare(EncodingConstraint.SevenBit);

        using var stream = new MemoryStream();
        message.WriteTo(stream);

        return Convert.ToBase64String(stream.ToArray());
    }

    public EmailResponse Send(List<string> recipients, string subject, string body)
        => Send(recipients, subject, body, ccRecipients: null, bccRecipients: null);

    public EmailResponse Send(List<string> recipients, string subject, string body, List<string> ccRecipients, List<string> bccRecipients)
    {
        try
        {
            var actualRecipients = GetActualRecipients(recipients);
            var message = BuildMessage(actualRecipients, subject, body, ResolveCopies(ccRecipients), ResolveCopies(bccRecipients));

            _graphClient.Users[_settings.GraphSenderEmail]
                .SendMail
                .PostAsync(new SendMailPostRequestBody
                {
                    Message = message,
                    SaveToSentItems = true
                }).GetAwaiter().GetResult();

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {
            return EmailResponse.ErrorResponse("Errore nell'invio dell'email via Graph", ex);
        }
    }

    public EmailResponse Send(List<string> recipients, string subject, string body, List<(MemoryStream Stream, string FileName)> pdfAttachments)
        => Send(recipients, subject, body, pdfAttachments, ccRecipients: null, bccRecipients: null);

    public EmailResponse Send(List<string> recipients, string subject, string body, List<(MemoryStream Stream, string FileName)> pdfAttachments, List<string> ccRecipients, List<string> bccRecipients)
    {
        try
        {
            var actualRecipients = GetActualRecipients(recipients);
            var message = BuildMessage(actualRecipients, subject, body, ResolveCopies(ccRecipients), ResolveCopies(bccRecipients));

            if (pdfAttachments != null && pdfAttachments.Count > 0)
            {
                var attachments = new List<Attachment>();
                foreach (var (stream, fileName) in pdfAttachments)
                {
                    stream.Position = 0;
                    attachments.Add(new FileAttachment
                    {
                        Name = fileName,
                        ContentType = "application/pdf",
                        ContentBytes = stream.ToArray()
                    });
                }
                message.Attachments = attachments;
            }

            _graphClient.Users[_settings.GraphSenderEmail]
                .SendMail
                .PostAsync(new SendMailPostRequestBody
                {
                    Message = message,
                    SaveToSentItems = true
                }).GetAwaiter().GetResult();

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {
            return EmailResponse.ErrorResponse("Errore nell'invio dell'email via Graph", ex);
        }
    }

    public async Task<EmailResponse> SendAsync(string recipient, string subject, string body)
    {
        return await SendAsync(new List<string> { recipient }, subject, body);
    }

    public async Task<EmailResponse> SendAsync(List<string> recipients, string subject, string body)
    {
        try
        {
            var actualRecipients = GetActualRecipients(recipients);
            var message = BuildMessage(actualRecipients, subject, body);

            await _graphClient.Users[_settings.GraphSenderEmail]
                .SendMail
                .PostAsync(new SendMailPostRequestBody
                {
                    Message = message,
                    SaveToSentItems = true
                });

            return EmailResponse.SuccessResponse();
        }
        catch (Exception ex)
        {
            return EmailResponse.ErrorResponse("Errore nell'invio dell'email via Graph", ex);
        }
    }

    public EmailResponse TestSettings(string recipient)
    {
        return Send(recipient, "Test invio messaggio", "Questa è una prova di invio email con Microsoft Graph.");
    }

    public List<GraphEmailMessage> GetMessages(int top = 10)
    {
        var messagesPage = _graphClient.Users[_settings.GraphSenderEmail]
            .Messages
            .GetAsync(config =>
            {
                config.QueryParameters.Top = top;
                config.QueryParameters.Select = new[] { "subject", "from", "receivedDateTime", "bodyPreview", "isRead" };
                config.QueryParameters.Orderby = new[] { "receivedDateTime desc" };
            }).GetAwaiter().GetResult();

        return MapMessages(messagesPage?.Value);
    }

    public List<GraphEmailMessage> GetUnreadMessages(int top = 5)
    {
        var messagesPage = _graphClient.Users[_settings.GraphSenderEmail]
            .Messages
            .GetAsync(config =>
            {
                config.QueryParameters.Top = top;
                config.QueryParameters.Filter = "isRead eq false";
                config.QueryParameters.Select = new[] { "subject", "from", "receivedDateTime", "bodyPreview", "isRead" };
                config.QueryParameters.Orderby = new[] { "receivedDateTime desc" };
            }).GetAwaiter().GetResult();

        return MapMessages(messagesPage?.Value);
    }

    private List<string> GetActualRecipients(List<string> recipients)
    {
        if (_settings.DemoMode)
        {
            return new List<string> { _settings.DemoModeRecipient };
        }
        return recipients;
    }

    /// <summary>
    /// In modalità demo le copie (Cc/Bcc) vengono soppresse: tutto il traffico
    /// è già rediretto al solo destinatario di test in <see cref="GetActualRecipients"/>.
    /// </summary>
    private List<string> ResolveCopies(List<string> copies)
        => _settings.DemoMode ? null : copies;

    private static Message BuildMessage(List<string> recipients, string subject, string body,
        List<string> ccRecipients = null, List<string> bccRecipients = null)
    {
        var message = new Message
        {
            Subject = subject,
            Body = new ItemBody
            {
                ContentType = BodyType.Html,
                Content = body
            },
            ToRecipients = recipients.Select(ToRecipient).ToList()
        };

        if (ccRecipients != null && ccRecipients.Count > 0)
            message.CcRecipients = ccRecipients.Select(ToRecipient).ToList();

        if (bccRecipients != null && bccRecipients.Count > 0)
            message.BccRecipients = bccRecipients.Select(ToRecipient).ToList();

        return message;
    }

    private static Recipient ToRecipient(string address)
        => new Recipient { EmailAddress = new EmailAddress { Address = address } };

    private static List<GraphEmailMessage> MapMessages(List<Message> messages)
    {
        if (messages == null)
            return new List<GraphEmailMessage>();

        return messages.Select(m => new GraphEmailMessage
        {
            Subject = m.Subject,
            From = m.From?.EmailAddress?.Address,
            ReceivedDateTime = m.ReceivedDateTime,
            BodyPreview = m.BodyPreview,
            IsRead = m.IsRead ?? false
        }).ToList();
    }
}
