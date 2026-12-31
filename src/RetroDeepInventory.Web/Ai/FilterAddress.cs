using System.Globalization;
using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Web.Ai;

/// <summary>Critères écrits dans l'adresse d'une liste : la page se recharge, se garde en favori et se partage sans nouvelle demande à l'IA.</summary>
internal static class FilterAddress
{
    public const string Words = "mots";
    public const string Sentence = "phrase";
    public const string Sold = "vendus";
    public const string Query = "requete";
    private const int MaxLength = 200;

    public static string Write(string page, HardwareFilter filter, string? sentence, bool includesSold)
    {
        var query = new QueryString();
        void Add(string key, object? value)
        {
            if (value is not null)
            {
                query = query.Add(key, value is bool choice ? choice ? "oui" : "non" : Convert.ToString(value, CultureInfo.InvariantCulture)!);
            }
        }

        Add(Query, filter.Query?.ToNeutral());
        Add(Words, filter.Words);
        Add(Sentence, sentence);
        Add(Sold, includesSold ? "true" : null);
        Add("machine", filter.Family);
        Add("type", filter.Category);
        Add("genre", filter.Genre);
        Add("fabricant", filter.Manufacturer);
        Add("support", filter.Medium);
        Add("depuis", filter.YearFrom);
        Add("jusque", filter.YearTo);
        Add("marche", filter.Working);
        Add("etat", filter.Condition);
        Add("boite", filter.HasOriginalBox);
        Add("prete", filter.IsLent);
        Add("vendu", filter.IsSold);
        Add("lieu", filter.Location);
        return page + query;
    }

    /// <summary>Adresse d'une requête refusée : la page la montre encore, avec ce qui ne va pas.</summary>
    public static string WriteRefused(string page, string text, bool includesSold) => page
        + QueryString.Create([KeyValuePair.Create(Query, (string?)text.TrimStart()[1..].Trim()), .. includesSold ? [KeyValuePair.Create(Sold, (string?)"true")] : Array.Empty<KeyValuePair<string, string?>>()]);

    /// <summary>Texte de la requête contenue dans l'adresse, ou <see langword="null"/>.</summary>
    public static string? FindQuery(IQueryCollection query) =>
        query.ContainsKey(Query) ? $"{CollectionQuery.Prefix} {query[Query]}" : null;

    /// <summary>Une valeur illisible est ignorée, mais pas une requête : sans elle, la liste montrerait trop de fiches.</summary>
    /// <exception cref="QueryException">La requête n'est pas correcte.</exception>
    public static HardwareFilter Read(IQueryCollection query, HardwareKind kind, bool seesPersonalData)
    {
        var asked = FindQuery(query) is { } text ? CollectionQuery.Read(text, kind, QueryLabels.Words, seesPersonalData) : HardwareFilter.Empty;
        string? Text(string key) => query[key].ToString().Trim() is { Length: > 0 } text ? text[..Math.Min(text.Length, MaxLength)] : null;
        int? Year(string key) => int.TryParse(Text(key), NumberStyles.None, CultureInfo.InvariantCulture, out var year) ? year : null;
        bool? Choice(string key) => Text(key) switch { "oui" => true, "non" => false, _ => null };
        return new HardwareFilter
        {
            Query = asked.Query,
            Words = Text(Words) ?? asked.Words,
            Family = Text("machine"),
            Category = Text("type"),
            Genre = Text("genre"),
            Manufacturer = Text("fabricant"),
            Medium = Text("support"),
            YearFrom = Year("depuis"),
            YearTo = Year("jusque"),
            Working = Enum.TryParse<WorkingState>(Text("marche"), out var working) && Enum.IsDefined(working) ? working : null,
            Condition = Text("etat"),
            HasOriginalBox = Choice("boite"),
            IsLent = Choice("prete"),
            IsSold = Choice("vendu"),
            Location = Text("lieu"),
        };
    }
}
