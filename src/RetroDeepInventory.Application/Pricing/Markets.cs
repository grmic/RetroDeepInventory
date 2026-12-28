namespace RetroDeepInventory.Application.Pricing;

/// <summary>Site d'annonces, ouvert dans le navigateur. L'application ne lit pas ses prix.</summary>
public sealed record SearchSite(string Name, string UrlPrefix)
{
    public Uri UrlFor(string search) => new(UrlPrefix + Uri.EscapeDataString(search.Trim()));
}

/// <summary>Pays du marché de l'occasion, avec sa monnaie et ses sites.</summary>
public sealed record Market(string Country, string Currency, IReadOnlyList<SearchSite> Sites);

public static class Markets
{
    public static IReadOnlyList<Market> All { get; } =
    [
        new("CH", "CHF", [new("Ricardo", "https://www.ricardo.ch/fr/s/"), EbaySold("ebay.ch")]),
        new("DE", "EUR", [EbaySold("ebay.de")]),
        new("AT", "EUR", [EbaySold("ebay.at")]),
        new("BE", "EUR", [new SearchSite("eBay", "https://www.befr.ebay.be/sch/i.html?LH_Sold=1&LH_Complete=1&_nkw=")]),
        new("CA", "CAD", [EbaySold("ebay.ca")]),
        new("ES", "EUR", [EbaySold("ebay.es")]),
        new("FR", "EUR", [EbaySold("ebay.fr")]),
        new("GB", "GBP", [EbaySold("ebay.co.uk")]),
        new("IT", "EUR", [EbaySold("ebay.it")]),
        new("US", "USD", [EbaySold("ebay.com")]),
    ];

    public static Market Default => All[0];

    public static Market Find(string? country) => All.FirstOrDefault(market => market.Country == country) ?? Default;

    // LH_Sold et LH_Complete limitent la recherche aux ventes conclues.
    private static SearchSite EbaySold(string host) => new(
        "eBay", $"https://www.{host}/sch/i.html?LH_Sold=1&LH_Complete=1&_nkw=");
}
