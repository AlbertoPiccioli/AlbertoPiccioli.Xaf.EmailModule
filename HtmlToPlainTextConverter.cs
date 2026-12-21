using System.Net;
using System.Text.RegularExpressions;

namespace EmailModule;

/// <summary>
/// Converte un corpo HTML nella versione <c>text/plain</c> da spedire come parte alternativa
/// del <c>multipart/alternative</c>.
/// </summary>
/// <remarks>
/// La conversione deve essere consapevole dei blocchi: cancellare i tag senza sostituirli
/// (come faceva la vecchia <c>StripHtmlTags</c>, che gestiva solo <c>&lt;br&gt;</c> e
/// <c>&lt;/p&gt;</c>) collassa in un'unica riga l'HTML esportato da DevExpress RichEdit, che
/// impagina con <c>&lt;div&gt;</c>, <c>&lt;span&gt;</c> e tabelle. I client che preferiscono la
/// parte testuale mostravano il messaggio "tutto compattato".
/// </remarks>
public static class HtmlToPlainTextConverter
{
    private const string CellSeparator = " | ";

    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.Singleline;

    // Il contenuto di <style>/<script> va rimosso insieme ai tag: rimuovendo solo i tag
    // (<[^>]+>) le regole CSS resterebbero come testo visibile nel corpo del messaggio.
    private static readonly Regex ScriptOrStyleBlock =
        new(@"<(script|style)\b[^>]*>.*?</\1\s*>", Flags);

    private static readonly Regex LineBreak = new(@"<br\s*/?>", Flags);

    // Sentinelli: la struttura della tabella va marcata prima di toccare i blocchi, perché
    // RichEdit annida un <p> dentro ogni <td>. Rimpiazzando </td> direttamente con " | " il
    // \n prodotto dal </p> interno spezzerebbe la cella su una riga a sé e la tabella si
    // sbriciolerebbe in una colonna. I sentinelli vengono poi risolti assorbendo gli spazi
    // e gli a capo che li circondano.
    private const string CellMark = "\u0001";
    private const string RowMark = "\u0002";

    private static readonly Regex CellEnd = new(@"</(td|th)\s*>", Flags);

    private static readonly Regex RowEnd = new(@"</tr\s*>", Flags);

    private static readonly Regex BlockEnd =
        new(@"</(p|div|li|ul|ol|table|blockquote|h[1-6])\s*>", Flags);

    private static readonly Regex AnyTag = new(@"<[^>]+>", Flags);

    // Anche \r: con l'HTML a capo CRLF (Windows) il \r restava fuori e la cella finiva su una riga a sé.
    private static readonly Regex CellMarkWithSpace = new($@"[ \t\r\n]*{CellMark}[ \t\r\n]*");

    private static readonly Regex RowMarkWithSpace = new($@"[ \t\r\n]*{RowMark}[ \t\r\n]*");

    // Gli a capo del sorgente HTML (indentazione fra i tag) non sono contenuto: senza questo
    // collasso, "</tr>\n  <tr>" produce due a capo e le righe di tabella escono separate da
    // una riga vuota.
    private static readonly Regex NewlineRuns = new(@"[ \t]*\n[ \t\n]*");

    public static string Convert(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;

        var text = ScriptOrStyleBlock.Replace(html, string.Empty);

        text = LineBreak.Replace(text, "\n");
        text = CellEnd.Replace(text, CellMark);
        text = RowEnd.Replace(text, RowMark);
        text = BlockEnd.Replace(text, "\n");
        text = AnyTag.Replace(text, string.Empty);

        text = WebUtility.HtmlDecode(text);
        text = text.Replace('\u00a0', ' '); // &nbsp; -> spazio normale

        // I sentinelli assorbono gli a capo generati dai blocchi annidati nelle celle.
        text = CellMarkWithSpace.Replace(text, CellSeparator);
        text = RowMarkWithSpace.Replace(text, "\n");

        return Normalize(text);
    }

    private static string Normalize(string text)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        text = NewlineRuns.Replace(text, "\n");

        var lines = text.Split('\n').Select(TrimLine);
        return string.Join("\n", lines).Trim();
    }

    private static string TrimLine(string line)
    {
        var trimmed = line.Trim();

        // L'ultima cella di ogni riga di tabella lascia un separatore in coda.
        return trimmed.EndsWith(CellSeparator.TrimEnd(), StringComparison.Ordinal)
            ? trimmed[..^CellSeparator.TrimEnd().Length].TrimEnd()
            : trimmed;
    }
}
