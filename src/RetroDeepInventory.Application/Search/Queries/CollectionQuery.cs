using System.Text;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search.Queries;

/// <summary>Partie d'une requête analysée.</summary>
internal abstract record QueryNode;

internal sealed record AllOf(IReadOnlyList<QueryNode> Parts) : QueryNode;

internal sealed record AnyOf(IReadOnlyList<QueryNode> Parts) : QueryNode;

internal sealed record NoneOf(QueryNode Part) : QueryNode;

internal sealed record QueryCondition(QueryField Field, QueryOperator Operator, QueryValue? Value) : QueryNode;

internal sealed record QuerySort(QueryField Field, bool IsDescending);

/// <summary>
/// Requête comme « ? machine:MSX et pas prixestimé tri:année- ». Le texte n'est jamais traduit en SQL : il devient un arbre
/// de conditions dont chaque champ et chaque valeur sont vérifiés, puis l'application compare elle-même les fiches.
/// </summary>
public sealed class CollectionQuery : IEquatable<CollectionQuery>
{
    public const char Prefix = '?';

    /// <summary>Sépare la requête des mots à chercher : « ? machine:MSX | konami ».</summary>
    internal const char WordsMark = '|';
    public const int MaxLength = SavedQuery.MaxQueryLength;
    private readonly QueryNode? _root;
    private readonly IReadOnlyList<QuerySort> _sort;

    internal CollectionQuery(QueryNode? root, IReadOnlyList<QuerySort> sort) => (_root, _sort) = (root, sort);

    /// <summary>Un critère porte sur une vente : les objets vendus sont alors montrés.</summary>
    public bool IsAboutSale => IsAbout(_root);

    /// <summary>La requête donne elle-même l'ordre des fiches.</summary>
    public bool IsSorted => _sort.Count > 0;

    /// <summary>La saisie est une requête, et non des mots à chercher.</summary>
    public static bool IsQuery(string? text) => text?.TrimStart() is [Prefix, ..];

    /// <summary>Lit une saisie qui commence par « ? ».</summary>
    /// <param name="text">Saisie.</param>
    /// <param name="kind">Partie de la collection.</param>
    /// <param name="words">Mots compris.</param>
    /// <param name="seesPersonalData">Sans cela, un champ personnel est refusé : ses valeurs sont cachées, et le résultat serait trompeur.</param>
    /// <returns>Filtre avec la requête et les mots écrits après « | ».</returns>
    /// <exception cref="QueryException">La requête n'est pas correcte.</exception>
    public static HardwareFilter Read(string text, HardwareKind kind, QueryVocabulary words, bool seesPersonalData = true)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(words);
        return new QueryParser(text, kind, words, seesPersonalData).Read();
    }

    /// <summary>Forme gardée dans une adresse, la même dans toutes les langues : « machine:MSX and not estimate ».</summary>
    public string ToNeutral() => Write(null);

    /// <summary>Forme affichée, avec les mots de la langue de l'interface.</summary>
    public string ToDisplay(QueryVocabulary words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return Write(words);
    }

    public bool Equals(CollectionQuery? other) => other is not null && ToNeutral() == other.ToNeutral();

    public override bool Equals(object? obj) => Equals(obj as CollectionQuery);

    public override int GetHashCode() => ToNeutral().GetHashCode(StringComparison.Ordinal);

    internal bool Matches(HardwareDraft draft, CellContext context) => _root is null || Matches(_root, draft, context);

    /// <summary>Trie les fiches. Celles qui n'ont pas de valeur viennent toujours en dernier.</summary>
    internal IEnumerable<T> Arrange<T>(IEnumerable<T> items, Func<T, HardwareDraft> draftOf, CellContext context)
    {
        IOrderedEnumerable<T>? ordered = null;
        foreach (var (field, isDescending) in _sort)
        {
            IComparable? KeyOf(T item) => field.SortKey(draftOf(item), context);
            ordered = ordered is null ? items.OrderBy(item => KeyOf(item) is null) : ordered.ThenBy(item => KeyOf(item) is null);
            ordered = isDescending ? ordered.ThenByDescending(KeyOf, KeyOrder) : ordered.ThenBy(KeyOf, KeyOrder);
        }

        return ordered ?? items;
    }

    private static readonly IComparer<IComparable?> KeyOrder = Comparer<IComparable?>.Create((x, y) => (x, y) switch
    {
        (string left, string right) => StringComparer.CurrentCultureIgnoreCase.Compare(left, right),
        (null, _) or (_, null) => (x is null ? 0 : 1) - (y is null ? 0 : 1),
        _ => x.CompareTo(y),
    });

    private static bool Matches(QueryNode node, HardwareDraft draft, CellContext context) => node switch
    {
        AllOf all => all.Parts.All(part => Matches(part, draft, context)),
        AnyOf any => any.Parts.Any(part => Matches(part, draft, context)),
        NoneOf none => !Matches(none.Part, draft, context),
        QueryCondition condition => condition.Field.Matches(draft, context, condition.Operator, condition.Value),
        _ => throw new InvalidOperationException(),
    };

    private static bool IsAbout(QueryNode? node) => node switch
    {
        AllOf all => all.Parts.Any(IsAbout),
        AnyOf any => any.Parts.Any(IsAbout),
        NoneOf none => IsAbout(none.Part),
        QueryCondition condition => condition.Field.IsAboutSale,
        _ => false,
    };

    private string Write(QueryVocabulary? words)
    {
        var text = new StringBuilder();
        if (_root is not null)
        {
            Write(text, _root, words, isInside: false);
        }

        foreach (var (field, isDescending) in _sort)
        {
            text.Append(text.Length > 0 ? " " : null).Append(LogicWord(QueryLogic.Sort, words)).Append(':')
                .Append(words?.WordOf(field) ?? field.Id).Append(isDescending ? '-' : '+');
        }

        return text.ToString();
    }

    private static void Write(StringBuilder text, QueryNode node, QueryVocabulary? words, bool isInside)
    {
        switch (node)
        {
            case AllOf or AnyOf:
                var (parts, logic) = node is AllOf all ? (all.Parts, QueryLogic.And) : (((AnyOf)node).Parts, QueryLogic.Or);
                text.Append(isInside ? "(" : null);
                for (var index = 0; index < parts.Count; index++)
                {
                    text.Append(index > 0 ? $" {LogicWord(logic, words)} " : null);
                    Write(text, parts[index], words, isInside: true);
                }

                text.Append(isInside ? ")" : null);
                break;
            case NoneOf none:
                text.Append(LogicWord(QueryLogic.Not, words)).Append(' ');
                Write(text, none.Part, words, isInside: true);
                break;
            case QueryCondition condition:
                text.Append(words?.WordOf(condition.Field) ?? condition.Field.Id);
                if (condition.Value is { } value)
                {
                    text.Append(MarkOf(condition.Operator)).Append(Quote(
                        words is not null && condition.Field.Choices.Count > 0 ? words.WordOf(condition.Field, value.Neutral) : value.Neutral));
                }

                break;
            default:
                throw new InvalidOperationException();
        }
    }

    private static string LogicWord(QueryLogic logic, QueryVocabulary? words) => words?.WordOf(logic) ?? logic switch
    {
        QueryLogic.And => "and",
        QueryLogic.Or => "or",
        QueryLogic.Not => "not",
        _ => "sort",
    };

    private static string MarkOf(QueryOperator used) => used switch
    {
        QueryOperator.Equal => "=",
        QueryOperator.NotEqual => "!=",
        QueryOperator.Less => "<",
        QueryOperator.Greater => ">",
        QueryOperator.LessOrEqual => "<=",
        QueryOperator.GreaterOrEqual => ">=",
        _ => ":",
    };

    /// <summary>Met entre guillemets une valeur qui contient un espace ou un signe du langage.</summary>
    internal static string Quote(string value) => value.Length > 0 && value != QueryParser.AnyValue && value.All(QueryParser.IsPlain)
        ? value
        : $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
