using System.Globalization;
using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Web.Ai;

/// <summary>Critères écrits dans l'adresse d'une liste : la page se recharge, se garde en favori et se partage sans nouvelle demande à l'IA.</summary>
internal static class FilterAddress
{
    public const string Words = "mots";
    public const string Sentence = "phrase";
    public const string Sold = "vendus";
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

    /// <summary>Une valeur illisible est ignorée.</summary>
    public static HardwareFilter Read(IQueryCollection query)
    {
        string? Text(string key) => query[key].ToString().Trim() is { Length: > 0 } text ? text[..Math.Min(text.Length, MaxLength)] : null;
        int? Year(string key) => int.TryParse(Text(key), NumberStyles.None, CultureInfo.InvariantCulture, out var year) ? year : null;
        bool? Choice(string key) => Text(key) switch { "oui" => true, "non" => false, _ => null };
        return new HardwareFilter
        {
            Words = Text(Words),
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
