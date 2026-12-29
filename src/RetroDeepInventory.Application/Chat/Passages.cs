using System.Text;

namespace RetroDeepInventory.Application.Chat;

/// <summary>Garde d'un long article son début et les passages liés à une question.</summary>
internal static class Passages
{
    /// <summary>Début toujours gardé : il présente l'objet.</summary>
    private const int IntroductionLength = 700;

    private const int MaxParagraphLength = 900;

    // « niveau » trouve « niveaux », et « level » trouve « levels ».
    private const int MinWordLength = 3;

    /// <param name="article">Un paragraphe par ligne.</param>
    /// <param name="words">Mots cherchés, les plus rares dans l'article comptant le plus.</param>
    /// <param name="length">Longueur à ne pas dépasser.</param>
    public static string Select(string article, IEnumerable<string> words, int length)
    {
        if (article.Length <= length)
        {
            return article;
        }

        var paragraphs = article.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).SelectMany(Cut).ToArray();
        var folded = paragraphs.Select(paragraph => WordsOf(paragraph).ToList()).ToList();
        var scores = new double[paragraphs.Length];
        foreach (var word in words.SelectMany(WordsOf).Where(word => word.Length >= MinWordLength).Distinct())
        {
            var found = Enumerable.Range(0, paragraphs.Length)
                .Where(index => folded[index].Any(other => other.StartsWith(word, StringComparison.Ordinal)))
                .ToList();
            foreach (var index in found)
            {
                scores[index] += Math.Log(1 + ((double)paragraphs.Length / found.Count));
            }
        }

        var kept = new SortedSet<int>();
        var left = length;
        for (var index = 0; index < paragraphs.Length && length - left < IntroductionLength; index++)
        {
            Keep(index);
        }

        // Le tri garde l'ordre de l'article entre deux passages de même valeur.
        foreach (var index in Enumerable.Range(0, paragraphs.Length).OrderByDescending(index => scores[index]))
        {
            Keep(index);
        }

        var text = new StringBuilder();
        foreach (var index in kept)
        {
            text.Append(text.Length > 0 && !kept.Contains(index - 1) ? "[…]\n" : string.Empty).Append(paragraphs[index]).Append('\n');
        }

        return ChatPrompts.Shorten(text.ToString().TrimEnd(), length);

        void Keep(int index)
        {
            // Cinq signes de plus : la fin de ligne et la marque d'un passage sauté.
            var size = paragraphs[index].Length + 5;
            if (!kept.Contains(index) && (size <= left || kept.Count == 0))
            {
                kept.Add(index);
                left -= size;
            }
        }
    }

    /// <summary>Certaines pages tiennent sur une seule ligne : elle est coupée à la fin d'une phrase, ou d'un mot.</summary>
    private static IEnumerable<string> Cut(string paragraph)
    {
        while (paragraph.Length > MaxParagraphLength)
        {
            var end = paragraph.LastIndexOf(". ", MaxParagraphLength, StringComparison.Ordinal);
            end = end > 0 ? end + 1 : paragraph.LastIndexOf(' ', MaxParagraphLength);
            end = end > 0 ? end : MaxParagraphLength;
            yield return paragraph[..end];
            paragraph = paragraph[end..].TrimStart();
        }

        yield return paragraph;
    }

    private static IEnumerable<string> WordsOf(string text) =>
        SearchText.Fold(text).Split(text.Where(sign => !char.IsLetterOrDigit(sign)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries);
}
