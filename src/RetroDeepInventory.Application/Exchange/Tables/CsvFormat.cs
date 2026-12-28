using System.Buffers;
using System.Text;

namespace RetroDeepInventory.Application.Exchange.Tables;

/// <summary>Lecture et écriture d'un CSV, d'après la RFC 4180, avec le séparateur « ; » attendu par Excel en Suisse et en France.</summary>
internal static class CsvFormat
{
    /// <summary>Un tableur exécute une cellule qui commence ainsi. Une apostrophe devant en fait un simple texte.</summary>
    private const string FormulaMarks = "=+-@\t\r";

    private static readonly SearchValues<char> QuotedMarks = SearchValues.Create(";,\t\"\r\n");

    public static string Write(IEnumerable<IReadOnlyList<string?>> rows)
    {
        var output = new StringBuilder();
        foreach (var row in rows)
        {
            output.AppendJoin(';', row.Select(Escape)).Append("\r\n");
        }

        return output.ToString();
    }

    /// <returns>Lignes non vides, avec leur numéro dans le fichier.</returns>
    /// <exception cref="TableRejectedException">Un guillemet n'est jamais fermé, ou est mal placé.</exception>
    public static List<(int Line, List<string> Cells)> Read(string text, int maxRows)
    {
        var separator = FindSeparator(text);
        var rows = new List<(int, List<string>)>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var line = 1;
        var rowLine = 1;
        var position = 0;

        void EndCell()
        {
            var value = cell.ToString();
            cells.Add(value is ['\'', var mark, ..] && FormulaMarks.Contains(mark, StringComparison.Ordinal) ? value[1..] : value);
            cell.Clear();
        }

        void EndRow()
        {
            EndCell();
            if (cells.Exists(value => !string.IsNullOrWhiteSpace(value)))
            {
                rows.Add(rows.Count < maxRows ? (rowLine, cells) : throw new TableRejectedException(TableFileProblem.TooManyRows));
            }

            cells = [];
        }

        while (position < text.Length)
        {
            var character = text[position++];
            if (character == '"' && cell.Length == 0)
            {
                position = ReadQuoted(text, position, cell, ref line);
                if (position < text.Length && text[position] != separator && text[position] is not ('\r' or '\n'))
                {
                    throw new TableRejectedException(TableFileProblem.BrokenQuotes);
                }
            }
            else if (character == separator)
            {
                EndCell();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && position < text.Length && text[position] == '\n')
                {
                    position++;
                }

                EndRow();
                rowLine = ++line;
            }
            else
            {
                cell.Append(character);
            }
        }

        EndRow();
        return rows;
    }

    private static int ReadQuoted(string text, int position, StringBuilder cell, ref int line)
    {
        while (position < text.Length)
        {
            var character = text[position++];
            if (character == '"')
            {
                if (position >= text.Length || text[position] != '"')
                {
                    return position;
                }

                position++;
            }
            else if (character == '\n')
            {
                line++;
            }

            cell.Append(character);
        }

        throw new TableRejectedException(TableFileProblem.BrokenQuotes);
    }

    /// <summary>Le séparateur est celui qui revient le plus dans la ligne des titres, hors guillemets.</summary>
    private static char FindSeparator(string text)
    {
        var counts = new Dictionary<char, int> { [';'] = 0, [','] = 0, ['\t'] = 0 };
        var isQuoted = false;
        foreach (var character in text)
        {
            if (character == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (!isQuoted && character is '\r' or '\n')
            {
                break;
            }
            else if (!isQuoted && counts.TryGetValue(character, out var count))
            {
                counts[character] = count + 1;
            }
        }

        return counts.MaxBy(entry => entry.Value).Key;
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var safe = FormulaMarks.Contains(value[0], StringComparison.Ordinal) ? "'" + value : value;
        return safe.AsSpan().ContainsAny(QuotedMarks) || safe != safe.Trim()
            ? $"\"{safe.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : safe;
    }
}
