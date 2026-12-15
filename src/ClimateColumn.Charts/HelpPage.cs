using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace ClimateColumn.Charts;

/// <summary>
/// The help file: docs/user-guide.md, built into the exe and shown as a formatted page in the
/// web browser.
/// </summary>
/// <remarks>
/// <para>The guide is embedded rather than looked up beside the exe, so F1 works wherever the exe
/// is copied, offline, and always matches the build it ships in. It stays a single source: the
/// Markdown is the guide in the repository and on GitHub, and this turns it into HTML each time
/// help is opened, so there is no generated copy to drift out of date.</para>
///
/// <para>A browser is the one viewer every Windows machine has. Windows' own .chm format would
/// need the retired HTML Help Workshop to build, and opening the .md directly needs an editor or
/// a Markdown viewer that may not be there.</para>
///
/// <para>The converter covers the Markdown the guide actually uses - headings, paragraphs, lists,
/// tables, fenced code, block quotes, rules, and inline code, bold, italic and links - not the
/// whole language. Heading ids follow GitHub's rule, so the guide's own #section links work the
/// same here as on GitHub; a test checks every one of them resolves.</para>
/// </remarks>
public static partial class HelpPage
{
    private const string Repository = "https://github.com/MarkAndersUK/ClimateColumn/blob/main/";

    /// <summary>The guide's Markdown, as embedded at build time.</summary>
    public static string Markdown()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("user-guide.md")
            ?? throw new InvalidOperationException("the user guide was not embedded in this build");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>Writes the page to the temp folder and opens it in the default browser.</summary>
    public static string Open(bool dark)
    {
        try
        {
            string folder = Path.Combine(Path.GetTempPath(), "ClimateColumn");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "user-guide.html");
            File.WriteAllText(path, ToHtml(Markdown(), dark), new UTF8Encoding(false));
            using var _ = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return "Opened the user guide in your browser";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or
                                       System.ComponentModel.Win32Exception)
        {
            return "Couldn't open the user guide: " + e.Message;
        }
    }

    /// <summary>Converts the guide's Markdown into a complete, self-contained HTML page.</summary>
    public static string ToHtml(string markdown, bool dark)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var body = new StringBuilder();
        string title = "ClimateColumn user guide";

        int i = 0;
        while (i < lines.Length)
        {
            string line = lines[i];

            if (string.IsNullOrWhiteSpace(line)) { i++; continue; }

            if (line.StartsWith("```"))
            {
                var code = new StringBuilder();
                for (i++; i < lines.Length && !lines[i].StartsWith("```"); i++) code.AppendLine(lines[i]);
                i++;
                body.Append("<pre><code>").Append(WebUtility.HtmlEncode(code.ToString().TrimEnd('\n')))
                    .AppendLine("</code></pre>");
                continue;
            }

            var heading = HeadingPattern().Match(line);
            if (heading.Success)
            {
                int level = heading.Groups[1].Length;
                string text = heading.Groups[2].Value.Trim();
                if (level == 1) title = text;
                body.Append($"<h{level} id=\"{Slug(text)}\">").Append(Inline(text))
                    .AppendLine($"</h{level}>");
                i++;
                continue;
            }

            if (line.Trim() == "---") { body.AppendLine("<hr>"); i++; continue; }

            if (line.StartsWith('>'))
            {
                var quote = new List<string>();
                for (; i < lines.Length && lines[i].StartsWith('>'); i++) quote.Add(lines[i].TrimStart('>').Trim());
                body.Append("<blockquote><p>").Append(Inline(string.Join(' ', quote)))
                    .AppendLine("</p></blockquote>");
                continue;
            }

            if (line.StartsWith('|'))
            {
                var rows = new List<string>();
                for (; i < lines.Length && lines[i].StartsWith('|'); i++) rows.Add(lines[i]);
                AppendTable(body, rows);
                continue;
            }

            if (line.StartsWith("- "))
            {
                body.AppendLine("<ul>");
                while (i < lines.Length && lines[i].StartsWith("- "))
                {
                    var item = new StringBuilder(lines[i][2..].Trim());
                    // Continuation lines are indented under the item they belong to.
                    for (i++; i < lines.Length && lines[i].StartsWith("  ") && lines[i].Trim().Length > 0; i++)
                    {
                        item.Append(' ').Append(lines[i].Trim());
                    }
                    body.Append("<li>").Append(Inline(item.ToString())).AppendLine("</li>");
                }
                body.AppendLine("</ul>");
                continue;
            }

            // A paragraph runs until a blank line or the start of another block.
            var paragraph = new List<string>();
            for (; i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]) && !StartsBlock(lines[i]); i++)
            {
                paragraph.Add(lines[i].Trim());
            }
            body.Append("<p>").Append(Inline(string.Join(' ', paragraph))).AppendLine("</p>");
        }

        return Page(title, body.ToString(), dark);
    }

    /// <summary>GitHub's heading anchor: lower case, punctuation dropped, spaces to hyphens.</summary>
    public static string Slug(string heading)
    {
        string plain = InlineCodePattern().Replace(heading, "$1");
        var slug = new StringBuilder();
        foreach (char c in plain.ToLowerInvariant())
        {
            if (char.IsLetter(c) || char.IsNumber(c) || c == '-' || c == '_') slug.Append(c);
            else if (c == ' ') slug.Append('-');
        }
        return slug.ToString();
    }

    private static bool StartsBlock(string line) =>
        line.StartsWith("```") || line.StartsWith('#') || line.StartsWith('>') ||
        line.StartsWith('|') || line.StartsWith("- ") || line.Trim() == "---";

    private static void AppendTable(StringBuilder body, List<string> rows)
    {
        static string[] Cells(string row) =>
            row.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();

        body.AppendLine("<table>");
        body.Append("<thead><tr>");
        foreach (var cell in Cells(rows[0])) body.Append("<th>").Append(Inline(cell)).Append("</th>");
        body.AppendLine("</tr></thead><tbody>");
        // rows[1] is the |---|---| separator.
        foreach (var row in rows.Skip(2))
        {
            body.Append("<tr>");
            foreach (var cell in Cells(row)) body.Append("<td>").Append(Inline(cell)).Append("</td>");
            body.AppendLine("</tr>");
        }
        body.AppendLine("</tbody></table>");
    }

    /// <summary>Inline code, links, bold and italic. Code spans are protected first, so that
    /// asterisks and brackets inside them stay literal.</summary>
    private static string Inline(string text)
    {
        var spans = new List<string>();
        text = InlineCodePattern().Replace(text, m =>
        {
            spans.Add("<code>" + WebUtility.HtmlEncode(m.Groups[1].Value) + "</code>");
            return "\u0000" + (spans.Count - 1) + "\u0000";
        });

        text = WebUtility.HtmlEncode(text);
        text = LinkPattern().Replace(text, m =>
            $"<a href=\"{Href(WebUtility.HtmlDecode(m.Groups[2].Value))}\">{m.Groups[1].Value}</a>");
        text = BoldPattern().Replace(text, "<strong>$1</strong>");
        text = ItalicPattern().Replace(text, "<em>$1</em>");

        return SpanPattern().Replace(text, m => spans[int.Parse(m.Groups[1].Value)]);
    }

    /// <summary>The page lives in the temp folder, so links to other repository files go to
    /// GitHub; #anchors stay on the page.</summary>
    private static string Href(string target)
    {
        if (target.StartsWith('#') || target.Contains("://")) return WebUtility.HtmlEncode(target);
        string path = target.StartsWith("../") ? target[3..] : "docs/" + target;
        return WebUtility.HtmlEncode(Repository + path);
    }

    private static string Page(string title, string body, bool dark)
    {
        var t = dark ? ChartTheme.Dark : ChartTheme.Light;
        static string Hex(System.Drawing.Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
        string accent = Hex(t.Series[0]);

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{WebUtility.HtmlEncode(title)}}</title>
            <style>
              :root { color-scheme: {{(dark ? "dark" : "light")}}; }
              body { margin: 0; background: {{Hex(t.Plane)}}; color: {{Hex(t.Ink)}};
                     font: 16px/1.6 "Segoe UI", system-ui, sans-serif; }
              main { max-width: 860px; margin: 0 auto; padding: 32px 28px 80px; }
              h1 { font-size: 2em; margin: 0 0 .4em; }
              h2 { font-size: 1.45em; margin: 2.2em 0 .6em; padding-bottom: .25em;
                   border-bottom: 1px solid {{Hex(t.Grid)}}; }
              h3 { font-size: 1.15em; margin: 1.8em 0 .5em; }
              p, ul, table, pre, blockquote { margin: 0 0 1em; }
              a { color: {{accent}}; }
              code { font: .9em Consolas, "Cascadia Mono", monospace; background: {{Hex(t.Surface)}};
                     border: 1px solid {{Hex(t.Grid)}}; border-radius: 4px; padding: .05em .3em; }
              pre { background: {{Hex(t.Surface)}}; border: 1px solid {{Hex(t.Grid)}};
                    border-radius: 6px; padding: 12px 14px; overflow-x: auto; }
              pre code { background: none; border: 0; padding: 0; font-size: .88em; }
              table { border-collapse: collapse; width: 100%; font-size: .94em; }
              th, td { text-align: left; vertical-align: top; padding: 6px 10px;
                       border-bottom: 1px solid {{Hex(t.Grid)}}; }
              th { color: {{Hex(t.InkSecondary)}}; font-weight: 600; }
              td:first-child code { white-space: nowrap; }
              blockquote { margin-left: 0; padding: 10px 16px; background: {{Hex(t.Surface)}};
                           border-left: 3px solid {{accent}}; border-radius: 0 6px 6px 0; }
              blockquote p { margin: 0; }
              hr { border: 0; border-top: 1px solid {{Hex(t.Grid)}}; margin: 2em 0; }
              @media print { body { background: #fff; color: #000; } main { max-width: none; } }
            </style>
            </head>
            <body>
            <main>
            {{body}}
            </main>
            </body>
            </html>
            """;
    }

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$")] private static partial Regex HeadingPattern();
    [GeneratedRegex(@"`([^`]+)`")] private static partial Regex InlineCodePattern();
    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")] private static partial Regex LinkPattern();
    [GeneratedRegex(@"\*\*(.+?)\*\*")] private static partial Regex BoldPattern();
    [GeneratedRegex(@"(?<![\*\w])\*(?!\s)(.+?)(?<!\s)\*(?![\*\w])")] private static partial Regex ItalicPattern();
    [GeneratedRegex("\u0000(\\d+)\u0000")] private static partial Regex SpanPattern();
}
