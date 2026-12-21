using EmailModule.BusinessObjects;
using FluentAssertions;
using MimeKit;
using Xunit;

namespace EmailModule.Tests;

public class EmailServiceDemoModeTests
{
    private const string DemoRecipient = "demo@example.net";

    private static EmailService Service(bool demoMode, string demoRecipient = DemoRecipient) =>
        new(new EmailSettings
        {
            Name = "EzDoc",
            Username = "noreply@example.com",
            Provider = EmailProvider.Smtp,
            DemoMode = demoMode,
            DemoModeRecipient = demoRecipient,
        });

    /// <summary>
    /// Un MimeMessage costruito a mano non passa da CreateMessage: senza la redirezione dentro
    /// Send raggiungerebbe i destinatari reali da un ambiente demo.
    /// </summary>
    private static MimeMessage HandBuilt()
    {
        var m = new MimeMessage();
        m.From.Add(new MailboxAddress("EzDoc", "noreply@example.com"));
        m.To.Add(new MailboxAddress("Utente", "utente@example.org"));
        m.Cc.Add(new MailboxAddress("Manager", "manager@example.org"));
        m.Bcc.Add(new MailboxAddress("Archivio", "archivio@example.org"));
        m.Subject = "Reset password";
        m.Body = new TextPart("html") { Text = "<p>link</p>" };
        return m;
    }

    [Fact]
    public void ApplyDemoMode_MessaggioCostruitoAMano_RedirigeEScartaLeCopie()
    {
        var message = Service(demoMode: true).ApplyDemoMode(HandBuilt());

        message.To.Mailboxes.Select(m => m.Address).Should().Equal(DemoRecipient);
        message.Cc.Count.Should().Be(0);
        message.Bcc.Count.Should().Be(0);
    }

    [Fact]
    public void ApplyDemoMode_DemoSpento_NonToccaNulla()
    {
        var message = Service(demoMode: false, demoRecipient: null).ApplyDemoMode(HandBuilt());

        message.To.Mailboxes.Select(m => m.Address).Should().Equal("utente@example.org");
        message.Cc.Mailboxes.Select(m => m.Address).Should().Equal("manager@example.org");
        message.Bcc.Mailboxes.Select(m => m.Address).Should().Equal("archivio@example.org");
    }

    /// <summary>
    /// Riapplicarlo a un messaggio già rediretto (quello che succede quando il body arriva da
    /// CreateMessage e poi passa da Send) non deve cambiare nulla.
    /// </summary>
    [Fact]
    public void ApplyDemoMode_EIdempotente()
    {
        var service = Service(demoMode: true);
        var message = service.ApplyDemoMode(HandBuilt());
        service.ApplyDemoMode(message);

        message.To.Mailboxes.Select(m => m.Address).Should().Equal(DemoRecipient);
        message.Cc.Count.Should().Be(0);
        message.Bcc.Count.Should().Be(0);
    }

    /// <summary>
    /// DemoMode attivo senza destinatario configurato: meglio fallire che spedire a chi non deve
    /// ricevere. Vale sia per ApplyDemoMode sia per CreateMessage.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DemoModeSenzaDestinatario_Solleva(string demoRecipient)
    {
        var service = Service(demoMode: true, demoRecipient: demoRecipient);

        service.Invoking(s => s.ApplyDemoMode(HandBuilt()))
            .Should().Throw<InvalidOperationException>().WithMessage("*DemoModeRecipient*");

        service.Invoking(s => s.CreateMessage(
                [new MailboxAddress("Utente", "utente@example.org")], "Oggetto", "<p>corpo</p>"))
            .Should().Throw<InvalidOperationException>().WithMessage("*DemoModeRecipient*");
    }

    /// <summary>
    /// In demo mode l'invio non deve raggiungere destinatari reali: Send applica la redirezione
    /// prima di consegnare il messaggio. Qui l'SMTP non esiste, quindi l'invio fallisce — ma il
    /// messaggio che ci passa sotto le mani deve già essere stato ripulito.
    /// </summary>
    [Fact]
    public void Send_InDemoMode_RedirigeIlMessaggioPrimaDiProvareAConsegnarlo()
    {
        var message = HandBuilt();

        var result = Service(demoMode: true).Send(message); // fallisce: nessun server SMTP

        result.Success.Should().BeFalse();
        message.To.Mailboxes.Select(m => m.Address).Should().Equal(DemoRecipient);
        message.Cc.Count.Should().Be(0);
        message.Bcc.Count.Should().Be(0);
    }
}
