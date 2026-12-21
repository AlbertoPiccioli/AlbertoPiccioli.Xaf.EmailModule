using EmailModule.BusinessObjects;
using FluentAssertions;
using MimeKit;
using Xunit;

namespace EmailModule.Tests;

public class EmailServiceCreateMessageTests
{
    private const string RichEditLikeBody = """
        <html><body>
        <p style="margin:0pt;"><span>Buongiorno,</span></p>
        <table><tr><td>DURC</td><td>Scaduto</td></tr></table>
        </body></html>
        """;

    private static EmailService CreateService() => new(new EmailSettings
    {
        Name = "EzDoc",
        Username = "noreply@example.com",
        Provider = EmailProvider.Smtp,
    });

    [Fact]
    public void CreateMessage_ProduceMultipartAlternativeConPlainEHtml()
    {
        var recipients = new List<MailboxAddress> { new("Dest", "dest@example.com") };

        var message = CreateService().CreateMessage(recipients, "Scadenze", RichEditLikeBody);

        var mixed = message.Body.Should().BeOfType<Multipart>().Subject;
        mixed.ContentType.MimeType.Should().Be("multipart/mixed");

        var alternative = mixed.OfType<Multipart>().Single();
        alternative.ContentType.MimeType.Should().Be("multipart/alternative");

        var parts = alternative.OfType<TextPart>().ToList();
        parts.Should().HaveCount(2);
        parts[0].ContentType.MimeType.Should().Be("text/plain");
        parts[1].ContentType.MimeType.Should().Be("text/html");
    }

    [Fact]
    public void CreateMessage_LaParteTestuale_NonArrivaCompattata()
    {
        var recipients = new List<MailboxAddress> { new("Dest", "dest@example.com") };

        var message = CreateService().CreateMessage(recipients, "Scadenze", RichEditLikeBody);

        var plain = message.Body.Should().BeOfType<Multipart>().Subject
            .OfType<Multipart>().Single()
            .OfType<TextPart>().First(p => p.ContentType.MimeType == "text/plain");

        plain.Text.Trim().Split('\n').Should().HaveCountGreaterThan(1);
        plain.Text.Should().Contain("DURC | Scaduto");
    }
}
