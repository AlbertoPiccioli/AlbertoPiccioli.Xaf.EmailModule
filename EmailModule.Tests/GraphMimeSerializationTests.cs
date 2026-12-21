using System.Text;
using EmailModule.BusinessObjects;
using FluentAssertions;
using MimeKit;
using Xunit;

namespace EmailModule.Tests;

/// <summary>
/// Il modello <c>Message</c> di Graph trasporta un solo <c>ItemBody</c>, quindi non può esprimere un
/// multipart/alternative: passando di lì la parte text/plain veniva persa. Il path MIME serializza
/// il messaggio così com'è. Qui si verifica la serializzazione, che è l'unica parte deterministica:
/// la chiamata HTTP a Graph richiede un tenant e non è coperta da test.
/// </summary>
public class GraphMimeSerializationTests
{
    private const string Html = "<html><body><table><tr><td><p>DURC</p></td><td><p>Scaduto</p></td></tr></table></body></html>";

    private static MimeMessage BuiltByCreateMessage()
    {
        var service = new EmailService(new EmailSettings
        {
            Name = "EzDoc",
            Username = "noreply@example.com",
            Provider = EmailProvider.Smtp,
        });

        return service.CreateMessage(
            [new MailboxAddress("Fornitore", "fornitore@example.org")],
            "Scadenze",
            Html,
            [new MailboxAddress("Manager", "manager@example.org")]);
    }

    private static MimeMessage RoundTrip(MimeMessage message)
    {
        var bytes = Convert.FromBase64String(GraphEmailService.ToBase64Mime(message));
        using var stream = new MemoryStream(bytes);

        return MimeMessage.Load(stream);
    }

    [Fact]
    public void ToBase64Mime_ProduceBase64Valido()
    {
        var base64 = GraphEmailService.ToBase64Mime(BuiltByCreateMessage());

        base64.Should().NotBeNullOrWhiteSpace();
        // Graph rifiuta con "Invalid base64 string for MIME content" qualunque cosa non decodifichi.
        var act = () => Convert.FromBase64String(base64);
        act.Should().NotThrow();
        Encoding.ASCII.GetString(Convert.FromBase64String(base64)).Should().StartWith("From:");
    }

    [Fact]
    public void ToBase64Mime_PreservaLaParteTestuale()
    {
        var reloaded = RoundTrip(BuiltByCreateMessage());

        reloaded.TextBody.Should().NotBeNullOrWhiteSpace();
        reloaded.TextBody.Should().Contain("DURC | Scaduto");
        reloaded.HtmlBody.Should().Contain("<table");
    }

    [Fact]
    public void ToBase64Mime_PreservaDestinatariOggettoECopie()
    {
        var reloaded = RoundTrip(BuiltByCreateMessage());

        reloaded.Subject.Should().Be("Scadenze");
        reloaded.From.Mailboxes.Select(m => m.Address).Should().Equal("noreply@example.com");
        reloaded.To.Mailboxes.Select(m => m.Address).Should().Equal("fornitore@example.org");
        reloaded.Cc.Mailboxes.Select(m => m.Address).Should().Equal("manager@example.org");
    }

    /// <summary>
    /// Il contenuto è italiano: accenti e trattini lunghi. Senza vincolo a 7 bit MimeKit emette i
    /// corpi in 8-bit, e RFC 5322 non lo ammette: il payload MIME deve essere puro ASCII.
    /// </summary>
    [Fact]
    public void ToBase64Mime_ContenutoAccentato_RestaSetteBit()
    {
        var service = new EmailService(new EmailSettings
        {
            Name = "EzDoc", Username = "noreply@example.com", Provider = EmailProvider.Smtp,
        });

        const string accentato = "<html><body><table><tr><td><p>Attività</p></td><td><p>—</p></td>" +
                                 "<td><p>Verificarne l'idoneità</p></td></tr></table></body></html>";
        var message = service.CreateMessage(
            [new MailboxAddress("Fornitore", "fornitore@example.org")], "Scadenzè", accentato);

        var raw = Convert.FromBase64String(GraphEmailService.ToBase64Mime(message));

        raw.Should().OnlyContain(b => b <= 127, "RFC 5322 è a 7 bit e Graph rifiuta payload non conformi");

        var reloaded = RoundTrip(message);
        reloaded.Subject.Should().Be("Scadenzè");
        reloaded.TextBody.Should().Contain("Attività");
        reloaded.TextBody.Should().Contain("—");
        reloaded.TextBody.Should().Contain("idoneità");
    }

    /// <summary>
    /// Il path JSON di Graph ri-estraeva gli allegati a mano; con il MIME viaggiano nel messaggio.
    /// </summary>
    [Fact]
    public void ToBase64Mime_PreservaGliAllegati()
    {
        var service = new EmailService(new EmailSettings
        {
            Name = "EzDoc", Username = "noreply@example.com", Provider = EmailProvider.Smtp,
        });

        var message = service.CreateMessage(
            [new MailboxAddress("Fornitore", "fornitore@example.org")], "Report", Html);
        using var pdf = new MemoryStream("%PDF-1.4 finto"u8.ToArray());
        service.AddPdfAttachement(message, pdf, "report.pdf");

        var reloaded = RoundTrip(message);

        reloaded.Attachments.OfType<MimePart>().Select(a => a.FileName).Should().Equal("report.pdf");
        reloaded.TextBody.Should().Contain("DURC | Scaduto");
    }
}
