using EmailModule.BusinessObjects;
using FluentAssertions;
using MimeKit;
using Xunit;

namespace EmailModule.Tests;

public class EmailServiceCcBccTests
{
    private const string Body = "<html><body><p>Documenti in scadenza</p></body></html>";
    private const string DemoRecipient = "demo@example.net";

    private static EmailService CreateService(bool demoMode = false) => new(new EmailSettings
    {
        Name = "EzDoc",
        Username = "noreply@example.com",
        Provider = EmailProvider.Smtp,
        DemoMode = demoMode,
        DemoModeRecipient = demoMode ? DemoRecipient : null,
    });

    private static List<MailboxAddress> Tos() =>
        [new("Fornitore", "fornitore@example.org")];

    private static List<MailboxAddress> Ccs() =>
        [new("Manager", "manager@example.org"), new("Ufficio", "ufficio@example.org")];

    private static List<MailboxAddress> Bccs() =>
        [new("Archivio", "archivio@example.org")];

    [Fact]
    public void CreateMessage_ConCcEBcc_LiAggiungeAlMessaggio()
    {
        var message = CreateService().CreateMessage(Tos(), "Scadenze", Body, Ccs(), Bccs());

        message.To.Mailboxes.Select(m => m.Address).Should().Equal("fornitore@example.org");
        message.Cc.Mailboxes.Select(m => m.Address)
            .Should().Equal("manager@example.org", "ufficio@example.org");
        message.Bcc.Mailboxes.Select(m => m.Address).Should().Equal("archivio@example.org");
    }

    /// <summary>
    /// In demo mode nessuna copia deve raggiungere destinatari reali: il To viene rediretto
    /// e Cc/Bcc vengono scartati.
    /// </summary>
    [Fact]
    public void CreateMessage_InDemoMode_RedirigeIlToEScartaCcEBcc()
    {
        var message = CreateService(demoMode: true).CreateMessage(Tos(), "Scadenze", Body, Ccs(), Bccs());

        message.To.Mailboxes.Select(m => m.Address).Should().Equal(DemoRecipient);
        message.Cc.Count.Should().Be(0);
        message.Bcc.Count.Should().Be(0);
    }

    [Fact]
    public void CreateMessage_CcENull_NonAggiungeNulla()
    {
        var message = CreateService().CreateMessage(Tos(), "Scadenze", Body, cc: null);

        message.Cc.Count.Should().Be(0);
        message.Bcc.Count.Should().Be(0);
    }

    /// <summary>
    /// L'overload con Cc/Bcc deve produrre lo stesso corpo di quello a tre argomenti.
    /// </summary>
    [Fact]
    public void CreateMessage_ConCc_IlCorpoRestaMultipartAlternative()
    {
        var message = CreateService().CreateMessage(Tos(), "Scadenze", Body, Ccs());

        var alternative = message.Body.Should().BeOfType<Multipart>().Subject
            .OfType<Multipart>().Single();
        alternative.ContentType.MimeType.Should().Be("multipart/alternative");

        var plain = alternative.OfType<TextPart>().First(p => p.ContentType.MimeType == "text/plain");
        plain.Text.Should().Contain("Documenti in scadenza");
    }

    /// <summary>
    /// Non-regressione: l'overload storico a tre argomenti continua a funzionare identico.
    /// </summary>
    [Fact]
    public void CreateMessage_OverloadATreArgomenti_InvariatoESenzaCopie()
    {
        var message = CreateService().CreateMessage(Tos(), "Scadenze", Body);

        var mixed = message.Body.Should().BeOfType<Multipart>().Subject;
        mixed.ContentType.MimeType.Should().Be("multipart/mixed");
        mixed.OfType<Multipart>().Single().ContentType.MimeType.Should().Be("multipart/alternative");
        message.Cc.Count.Should().Be(0);
        message.Bcc.Count.Should().Be(0);
    }
}
