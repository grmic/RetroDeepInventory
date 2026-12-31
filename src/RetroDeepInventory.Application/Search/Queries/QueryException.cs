namespace RetroDeepInventory.Application.Search.Queries;

public enum QueryProblem
{
    TooLong,
    Empty,
    UnknownField,

    /// <summary>Le champ existe, mais pas pour cette partie de la collection.</summary>
    FieldNotHere,

    /// <summary>Le compte ne voit pas les données personnelles.</summary>
    PersonalField,
    OperatorNotAllowed,
    ValueExpected,
    InvalidValue,
    ConditionExpected,
    UnexpectedText,
    UnclosedQuote,
    UnclosedParenthesis,
    TooDeep,
    TooManyConditions,
    InvalidSort,
}

/// <summary>Requête refusée. L'interface l'explique dans sa langue.</summary>
public sealed class QueryException(QueryProblem problem, string? text = null, QueryField? about = null)
    : Exception($"Requête refusée : {problem}")
{
    public QueryProblem Problem => problem;

    /// <summary>Partie de la saisie qui pose problème.</summary>
    public string? Text => text;

    /// <summary>Champ dont la valeur est refusée.</summary>
    public QueryField? Field => about;
}
