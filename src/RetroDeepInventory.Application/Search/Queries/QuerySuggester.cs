using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search.Queries;

/// <summary>Ce que la personne écrit à l'endroit du curseur.</summary>
/// <param name="Field">Champ dont la valeur est en cours de saisie, ou <see langword="null"/> si c'est un nom de champ.</param>
/// <param name="Typed">Début déjà écrit.</param>
/// <param name="Start">Place de ce début dans la saisie.</param>
/// <param name="Length">Longueur à remplacer.</param>
public sealed record QueryCaret(QueryField? Field, string Typed, int Start, int Length);

/// <summary>Proposition pendant la saisie d'une requête.</summary>
/// <param name="Text">Texte à écrire.</param>
/// <param name="Field">Champ proposé, ou <see langword="null"/> pour une valeur ou un mot du langage.</param>
public sealed record QuerySuggestion(string Text, QueryField? Field);

/// <summary>Propose les champs, les mots du langage et les valeurs de la collection, dans la langue de l'interface.</summary>
public static class QuerySuggester
{
    private const int MaxValues = 50;

    /// <returns><see langword="null"/> s'il n'y a rien à proposer à cet endroit.</returns>
    public static QueryCaret? Locate(string? text, int caret, QueryVocabulary words)
    {
        ArgumentNullException.ThrowIfNull(words);
        if (!CollectionQuery.IsQuery(text))
        {
            return null;
        }

        var input = QueryParser.Straighten(text!);
        var first = input.IndexOf(CollectionQuery.Prefix, StringComparison.Ordinal) + 1;
        caret = Math.Clamp(caret, 0, input.Length);
        if (caret < first || QueryParser.FindWordsMark(input[..caret], first) >= 0)
        {
            return null;
        }

        // Début du mot, en gardant les espaces d'une valeur entre guillemets.
        var (start, isQuoted) = (first, false);
        for (var index = first; index < caret; index++)
        {
            isQuoted ^= input[index] == '"';
            if (!isQuoted && input[index] != '"' && !QueryParser.IsPlain(input[index]))
            {
                start = index + 1;
            }
        }

        // « !boîte » : le signe n'est pas dans le mot.
        start += input[start..caret] is ['!', ..] ? 1 : 0;
        var part = input[start..caret];
        var wordLength = part.TakeWhile(QueryParser.IsInWord).Count();
        if (wordLength == part.Length)
        {
            return new QueryCaret(null, part, start, part.Length);
        }

        var valueStart = wordLength + part[wordLength..].TakeWhile(letter => letter != '"' && !QueryParser.IsInWord(letter)).Count();
        var word = part[..wordLength];
        return words.FindLogic(word) == QueryLogic.Sort
            ? new QueryCaret(null, part[valueStart..], start + valueStart, part.Length - valueStart)
            : words.FindField(word) is { } field
                ? new QueryCaret(field, part[valueStart..].Trim('"'), start + valueStart, part.Length - valueStart)
                : null;
    }

    /// <param name="caret">Endroit de la saisie.</param>
    /// <param name="kind">Partie de la collection.</param>
    /// <param name="words">Mots compris.</param>
    /// <param name="values">Valeurs du champ présentes dans la collection.</param>
    public static IReadOnlyList<QuerySuggestion> Suggest(QueryCaret caret, HardwareKind kind, QueryVocabulary words, IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(caret);
        ArgumentNullException.ThrowIfNull(words);
        if (caret.Field is { } field)
        {
            var typed = SearchText.Fold(caret.Typed);
            return [.. (field.Choices.Count > 0 ? field.Choices.Select(value => words.WordOf(field, value)) : values)
                .Where(value => SearchText.Fold(value).Contains(typed, StringComparison.Ordinal))
                .OrderByDescending(value => SearchText.Fold(value).StartsWith(typed, StringComparison.Ordinal))
                .Take(MaxValues)
                .Select(value => new QuerySuggestion(CollectionQuery.Quote(value), null))];
        }

        var start = QueryVocabulary.Fold(caret.Typed);
        var logic = start.Length == 0
            ? []
            : Enum.GetValues<QueryLogic>()
                .Where(entry => QueryVocabulary.Fold(words.WordOf(entry)).StartsWith(start, StringComparison.Ordinal))
                .Select(entry => new QuerySuggestion(words.WordOf(entry) + (entry == QueryLogic.Sort ? ":" : " "), null));
        return [.. QueryField.All
            .Where(entry => entry.Kinds.Contains(kind) && words.WordsOf(entry).Any(word => QueryVocabulary.Fold(word).StartsWith(start, StringComparison.Ordinal)))
            .Select(entry => new QuerySuggestion(words.WordOf(entry), entry)), .. logic];
    }
}
