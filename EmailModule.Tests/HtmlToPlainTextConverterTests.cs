using EmailModule;
using FluentAssertions;
using Xunit;

namespace EmailModule.Tests;

public class HtmlToPlainTextConverterTests
{
    [Fact]
    public void Convert_Tabella_MetteOgniRigaSuUnaLineaEDivideLeCelleConPipe()
    {
        const string html = """
            <table>
              <tr><td>DURC</td><td>12/05/2026</td><td>Scaduto</td></tr>
              <tr><td>DVR</td><td>01/03/2026</td><td>Mancante</td></tr>
            </table>
            """;

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("DURC | 12/05/2026 | Scaduto\nDVR | 01/03/2026 | Mancante");
    }

    /// <summary>
    /// Forma reale dell'export RichEdit: ogni &lt;td&gt; contiene un &lt;p&gt;, e i tag sono
    /// indentati su righe separate. Se il separatore di cella non assorbe gli a capo prodotti
    /// dai blocchi annidati, la tabella si sbriciola in una colonna sola.
    /// </summary>
    [Fact]
    public void Convert_TabellaRichEditConParagrafiNelleCelle_RestaUnaRigaPerRecord()
    {
        const string html = """
            <table border="0" cellspacing="0" cellpadding="0">
            	<tr>
            		<td style="width:100pt;">
            			<p style="margin:0pt;"><span>DURC</span></p>
            		</td>
            		<td style="width:60pt;">
            			<p style="margin:0pt;"><span>12/05/2026</span></p>
            		</td>
            	</tr>
            	<tr>
            		<td><p><span>DVR</span></p></td>
            		<td><p><span>01/03/2026</span></p></td>
            	</tr>
            </table>
            """;

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("DURC | 12/05/2026\nDVR | 01/03/2026");
    }

    /// <summary>
    /// La regressione segnalata dal cliente: l'export HTML di RichEdit impagina con
    /// &lt;p&gt;/&lt;span&gt; e stili inline, senza &lt;br&gt; nudi. La vecchia StripHtmlTags
    /// cancellava i tag senza sostituirli e il messaggio arrivava "tutto compattato".
    /// </summary>
    [Fact]
    public void Convert_MarkupRichEditLike_NonCollassaSuUnaRigaSola()
    {
        const string html = """
            <html><body>
            <p style="margin:0pt;"><span style="font-family:'Century Gothic';">Buongiorno,</span></p>
            <p style="margin:0pt;"><span style="font-family:'Century Gothic';">documenti in scadenza:</span></p>
            <div><span>Riga finale</span></div>
            </body></html>
            """;

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Split('\n').Should().HaveCountGreaterThan(1);
        text.Should().Be("Buongiorno,\ndocumenti in scadenza:\nRiga finale");
    }

    [Fact]
    public void Convert_BloccoStyle_NonLasciaIlCssNelTesto()
    {
        const string html = """
            <html><head><style>.cs1 { font-family: Calibri; color: #000; }</style></head>
            <body><p>Testo visibile</p></body></html>
            """;

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("Testo visibile");
        text.Should().NotContain("font-family");
        text.Should().NotContain("cs1");
    }

    [Fact]
    public void Convert_BloccoScript_NonLasciaIlCodiceNelTesto()
    {
        const string html = "<body><script>var x = 1; if (x < 2) alert('ciao');</script><p>Testo</p></body>";

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("Testo");
        text.Should().NotContain("alert");
    }

    [Fact]
    public void Convert_BrEParagrafi_ContinuanoAFunzionare()
    {
        const string html = "<p>Prima riga<br>Seconda riga</p><p>Terzo paragrafo</p>";

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("Prima riga\nSeconda riga\nTerzo paragrafo");
    }

    [Fact]
    public void Convert_DecodificaLeEntitaEIlNbsp()
    {
        const string html = "<p>Cost&agrave; &amp; co.&nbsp;Fine</p>";

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("Costà & co. Fine");
        text.Should().NotContain("\u00a0");
    }

    /// <summary>
    /// Gli a capo del sorgente HTML e i blocchi vuoti non devono aprire righe vuote:
    /// fra due righe di testo c'è sempre un solo a capo.
    /// </summary>
    [Fact]
    public void Convert_NonProduceRigheVuote()
    {
        const string html = "<p>Uno</p>\n  <div></div>\n<div></div><p>Due</p>";

        var text = HtmlToPlainTextConverter.Convert(html);

        text.Should().Be("Uno\nDue");
        text.Should().NotContain("\n\n");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<div></div>")]
    public void Convert_InputVuotoOSoloTag_RestituisceStringaVuota(string html)
    {
        HtmlToPlainTextConverter.Convert(html).Should().BeEmpty();
    }
}
