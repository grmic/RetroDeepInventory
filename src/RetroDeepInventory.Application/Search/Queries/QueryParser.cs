using System.Text;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search.Queries;

/// <summary>Lit une requête. Il n'accepte que ce que prévoit le langage.</summary>
internal sealed class QueryParser
{
    /// <summary>« champ:* » veut dire la même chose que « champ » : renseigné.</summary>
    public const string AnyValue = "*";
    private const int MaxDepth = 8;
    private const int MaxConditions = 40;
    private const int MaxSorts = 3;
    private const int MaxWordsLength = 200;
    private const string Signs = "()\"&|";

    // Les signes les plus longs d'abord : « <= » ne doit pas être lu « < ».
    private static readonly (string Mark, QueryOperator Operator)[] Marks =
    [
        ("!=", QueryOperator.NotEqual), ("<>", QueryOperator.NotEqual), ("≠", QueryOperator.NotEqual),
        ("<=", QueryOperator.LessOrEqual), ("≤", QueryOperator.LessOrEqual), (">=", QueryOperator.GreaterOrEqual), ("≥", QueryOperator.GreaterOrEqual),
        (":", QueryOperator.Matches), ("=", QueryOperator.Equal), ("<", QueryOperator.Less), (">", QueryOperator.Greater),
    ];

    private readonly string _text;
    private readonly HardwareKind _kind;
    private readonly QueryVocabulary _words;
    private readonly bool _seesPersonalData;
    private readonly List<QuerySort> _sort = [];
    private int _end;
    private int _at;
    private int _conditions;

    public QueryParser(string text, HardwareKind kind, QueryVocabulary words, bool seesPersonalData)
    {
        _text = Straighten(text);
        _kind = kind;
        _words = words;
        _seesPersonalData = seesPersonalData;
        _at = _text.IndexOf(CollectionQuery.Prefix, StringComparison.Ordinal) + 1;
        _end = _text.Length;
    }

    public HardwareFilter Read()
    {
        if (_text.Length > CollectionQuery.MaxLength)
        {
            throw new QueryException(QueryProblem.TooLong);
        }

        string? words = null;
        if (FindWordsMark(_text, _at) is >= 0 and var mark)
        {
            words = _text[(mark + 1)..].Trim();
            words = words[..Math.Min(words.Length, MaxWordsLength)];
            _end = mark;
        }

        var root = ReadAny(0);
        SkipSpaces();
        if (_at < _end)
        {
            throw new QueryException(QueryProblem.UnexpectedText, Rest());
        }

        if (root is null && _sort.Count == 0)
        {
            return string.IsNullOrEmpty(words) ? throw new QueryException(QueryProblem.Empty) : new HardwareFilter { Words = words };
        }

        return new HardwareFilter { Query = new CollectionQuery(root, _sort), Words = string.IsNullOrEmpty(words) ? null : words };
    }

    /// <summary>macOS et Word remplacent les guillemets droits par des guillemets typographiques. La longueur ne change pas.</summary>
    public static string Straighten(string text) => text.Replace('“', '"').Replace('”', '"').Replace('„', '"').Replace('«', '"').Replace('»', '"');

    /// <returns>Place du « | » seul, hors des guillemets, ou -1.</returns>
    public static int FindWordsMark(string text, int from)
    {
        var isQuoted = false;
        for (var index = from; index < text.Length; index++)
        {
            if (text[index] == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (!isQuoted && text[index] == CollectionQuery.WordsMark)
            {
                if (index + 1 >= text.Length || text[index + 1] != CollectionQuery.WordsMark)
                {
                    return index;
                }

                index++;
            }
        }

        return -1;
    }

    /// <summary>Lettre qui peut être écrite dans une valeur sans guillemets.</summary>
    public static bool IsPlain(char letter) => !char.IsWhiteSpace(letter) && !Signs.Contains(letter, StringComparison.Ordinal);

    public static bool IsInWord(char letter) => IsPlain(letter) && letter is not ('!' or '≠' or '≤' or '≥' or ':' or '=' or '<' or '>');

    private QueryNode? ReadAny(int depth)
    {
        var parts = new List<QueryNode>();
        if (ReadAll(depth) is { } first)
        {
            parts.Add(first);
        }

        while (TryRead(QueryLogic.Or))
        {
            parts.Add((parts.Count > 0 ? ReadAll(depth) : null) ?? throw new QueryException(QueryProblem.ConditionExpected, _words.WordOf(QueryLogic.Or)));
        }

        return parts.Count > 1 ? new AnyOf(parts) : parts.FirstOrDefault();
    }

    private QueryNode? ReadAll(int depth)
    {
        var parts = new List<QueryNode>();
        while (!IsAtEnd())
        {
            // Deux conditions côte à côte sont liées par « et ».
            if (TryRead(QueryLogic.And) && (IsAtEnd() || (parts.Count == 0 && _sort.Count == 0)))
            {
                throw new QueryException(QueryProblem.ConditionExpected, _words.WordOf(QueryLogic.And));
            }

            if (Next() == QueryLogic.Sort)
            {
                ReadSort(depth);
            }
            else
            {
                parts.Add(ReadOne(depth));
            }
        }

        return parts.Count > 1 ? new AllOf(parts) : parts.FirstOrDefault();
    }

    private QueryNode ReadOne(int depth)
    {
        if (TryRead(QueryLogic.Not))
        {
            return IsAtEnd() || Next() is not (null or QueryLogic.Not)
                ? throw new QueryException(QueryProblem.ConditionExpected, _words.WordOf(QueryLogic.Not))
                : new NoneOf(ReadOne(depth));
        }

        if (_text[_at] != '(')
        {
            return ReadCondition();
        }

        if (depth == MaxDepth)
        {
            throw new QueryException(QueryProblem.TooDeep);
        }

        _at++;
        var inside = ReadAny(depth + 1);
        SkipSpaces();
        if (_at >= _end)
        {
            throw new QueryException(QueryProblem.UnclosedParenthesis);
        }

        _at++;
        return inside ?? throw new QueryException(QueryProblem.ConditionExpected, "(");
    }

    private QueryCondition ReadCondition()
    {
        var word = ReadWord();
        if (word.Length == 0)
        {
            throw new QueryException(QueryProblem.UnexpectedText, Rest());
        }

        var field = FindField(word);
        if (++_conditions > MaxConditions)
        {
            throw new QueryException(QueryProblem.TooManyConditions);
        }

        if (ReadOperator() is not { } used)
        {
            return new QueryCondition(field, QueryOperator.IsFilled, null);
        }

        if (!field.Accepts(used.Operator))
        {
            throw new QueryException(QueryProblem.OperatorNotAllowed, used.Mark, field);
        }

        var (text, isQuoted) = ReadValue();
        if (text.Length == 0)
        {
            throw new QueryException(QueryProblem.ValueExpected, word + used.Mark, field);
        }

        if (text == AnyValue && !isQuoted && used.Operator is QueryOperator.Matches or QueryOperator.Equal)
        {
            return new QueryCondition(field, QueryOperator.IsFilled, null);
        }

        return new QueryCondition(
            field, used.Operator, field.ReadValue(text, _words) ?? throw new QueryException(QueryProblem.InvalidValue, text, field));
    }

    private void ReadSort(int depth)
    {
        ReadWord();
        ReadOperator();
        var (text, _) = ReadValue();
        var word = text.TrimEnd('-', '+');
        if (depth > 0 || word.Length == 0 || _sort.Count == MaxSorts)
        {
            throw new QueryException(QueryProblem.InvalidSort);
        }

        _sort.Add(new QuerySort(FindField(word), text.EndsWith('-')));
    }

    private QueryField FindField(string word)
    {
        var field = _words.FindField(word) ?? throw new QueryException(QueryProblem.UnknownField, word);
        return !field.Kinds.Contains(_kind) ? throw new QueryException(QueryProblem.FieldNotHere, word)
            : field.Group is not null && !_seesPersonalData ? throw new QueryException(QueryProblem.PersonalField, word)
            : field;
    }

    private bool IsAtEnd()
    {
        SkipSpaces();
        return _at >= _end || _text[_at] == ')' || Next() == QueryLogic.Or;
    }

    /// <summary>Mot du langage à cet endroit. Suivi de « : », « tri » est un tri, et les autres mots seraient des champs.</summary>
    private QueryLogic? Next()
    {
        SkipSpaces();
        if (Follows("&&"))
        {
            return QueryLogic.And;
        }

        if (Follows("||"))
        {
            return QueryLogic.Or;
        }

        if (Follows("!") && !Follows("!="))
        {
            return QueryLogic.Not;
        }

        var start = _at;
        var logic = _words.FindLogic(ReadWord());
        var hasOperator = ReadOperator() is not null;
        _at = start;
        return logic is not null && (logic == QueryLogic.Sort) == hasOperator ? logic : null;
    }

    private bool TryRead(QueryLogic wanted)
    {
        if (Next() != wanted)
        {
            return false;
        }

        if (Follows("&&") || Follows("||"))
        {
            _at += 2;
        }
        else if (Follows("!"))
        {
            _at++;
        }
        else
        {
            ReadWord();
        }

        return true;
    }

    private bool Follows(string mark) => _at + mark.Length <= _end && string.CompareOrdinal(_text, _at, mark, 0, mark.Length) == 0;

    private void SkipSpaces()
    {
        while (_at < _end && char.IsWhiteSpace(_text[_at]))
        {
            _at++;
        }
    }

    private string ReadWord()
    {
        SkipSpaces();
        var start = _at;
        while (_at < _end && IsInWord(_text[_at]))
        {
            _at++;
        }

        return _text[start.._at];
    }

    private (string Mark, QueryOperator Operator)? ReadOperator()
    {
        var start = _at;
        SkipSpaces();
        foreach (var mark in Marks)
        {
            if (Follows(mark.Mark))
            {
                _at += mark.Mark.Length;
                return mark;
            }
        }

        _at = start;
        return null;
    }

    private (string Text, bool IsQuoted) ReadValue()
    {
        SkipSpaces();
        if (!Follows("\""))
        {
            var start = _at;
            while (_at < _end && IsPlain(_text[_at]))
            {
                _at++;
            }

            return (_text[start.._at], false);
        }

        // Deux guillemets de suite en donnent un dans la valeur.
        var value = new StringBuilder();
        for (_at++; _at < _end; _at++)
        {
            if (_text[_at] != '"')
            {
                value.Append(_text[_at]);
            }
            else if (_at + 1 < _end && _text[_at + 1] == '"')
            {
                value.Append('"');
                _at++;
            }
            else
            {
                _at++;
                return (value.ToString().Trim(), true);
            }
        }

        throw new QueryException(QueryProblem.UnclosedQuote);
    }

    private string Rest() => _text[_at.._end].Trim();
}
