using System.Text;

namespace RetroDeepInventory.Application.Search.Queries;

public enum QueryLogic
{
    And,
    Or,
    Not,
    Sort,
}

/// <summary>Mots d'une langue. Le premier de chaque liste est affiché, les suivants sont des synonymes acceptés.</summary>
/// <param name="Fields">Mots de chaque champ, par identifiant.</param>
/// <param name="Logic">« et », « ou », « pas » et « tri ».</param>
/// <param name="Values">Valeurs des champs à choix, par <see cref="QueryField.ValueKey"/>.</param>
public sealed record QueryWordList(
    IReadOnlyDictionary<string, IReadOnlyList<string>> Fields,
    IReadOnlyDictionary<QueryLogic, IReadOnlyList<string>> Logic,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Values);

/// <summary>
/// Mots compris dans une requête : les identifiants, ceux de la langue de l'interface, puis l'anglais.
/// Une requête gardée avec les identifiants se relit donc dans toutes les langues.
/// </summary>
/// <param name="current">Langue de l'interface.</param>
/// <param name="english">Toujours acceptée en plus.</param>
public sealed class QueryVocabulary(QueryWordList current, QueryWordList english)
{
    public string WordOf(QueryField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return current.Fields[field.Id][0];
    }

    public string WordOf(QueryLogic logic) => current.Logic[logic][0];

    public string WordOf(QueryField field, string value)
    {
        ArgumentNullException.ThrowIfNull(field);
        return current.Values[field.ValueKey(value)][0];
    }

    public IReadOnlyList<string> WordsOf(QueryField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return current.Fields[field.Id];
    }

    internal QueryField? FindField(string word) =>
        QueryField.All.FirstOrDefault(field => Same(field.Id, word))
        ?? QueryField.All.FirstOrDefault(field => Has(current.Fields[field.Id], word))
        ?? QueryField.All.FirstOrDefault(field => Has(english.Fields[field.Id], word));

    internal QueryLogic? FindLogic(string word)
    {
        foreach (var logic in Enum.GetValues<QueryLogic>())
        {
            if (Has(current.Logic[logic], word) || Has(english.Logic[logic], word))
            {
                return logic;
            }
        }

        return null;
    }

    internal string? FindValue(QueryField field, string word) =>
        field.Choices.FirstOrDefault(value => Same(value, word))
        ?? field.Choices.FirstOrDefault(value => Has(current.Values[field.ValueKey(value)], word))
        ?? field.Choices.FirstOrDefault(value => Has(english.Values[field.ValueKey(value)], word));

    /// <summary>« Prix-estimé », « prixestime » et « PRIX ESTIMÉ » sont le même mot.</summary>
    public static string Fold(string word)
    {
        var folded = new StringBuilder();
        foreach (var letter in SearchText.Fold(word).Where(char.IsLetterOrDigit))
        {
            folded.Append(letter);
        }

        return folded.ToString();
    }

    private static bool Has(IReadOnlyList<string> words, string word) => words.Any(known => Same(known, word));

    private static bool Same(string known, string word) => Fold(known) == Fold(word);
}
