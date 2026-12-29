using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Online;

/// <summary>Lit l'encadré d'un article Wikipédia, en anglais ou en français. Aucun script de la page n'est exécuté.</summary>
internal static partial class InfoboxReader
{
    // Les titres sont comparés sans accents ni majuscules, dans l'ordre de préférence.
    private static readonly Dictionary<FactField, string[]> Labels = new()
    {
        [FactField.Manufacturer] = ["manufacturer", "fabricant", "constructeur", "developer", "developpeur"],
        [FactField.Year] = ["release date", "release dates", "released", "release", "introduced", "date de sortie", "sortie", "date de lancement", "annee"],
        [FactField.Family] = ["product family", "family", "famille", "gamme"],
        [FactField.Connector] = ["connector", "connection", "interface", "connectivity", "connecteur", "connexion", "connectique", "connectivite"],
        [FactField.Processor] = ["cpu", "processor", "processeur", "microprocesseur"],
        [FactField.Memory] = ["memory", "ram", "memoire", "memoire vive"],
        [FactField.Display] = ["display", "graphics", "affichage", "ecran", "carte graphique", "processeur graphique"],
        [FactField.Sound] = ["sound", "audio", "son", "processeur sonore", "carte son"],
        [FactField.BuiltInLanguage] = ["operating system", "systeme d'exploitation", "environnement"],
        [FactField.Ports] = ["connectivity", "ports", "input", "controller input", "connectique", "connectivite", "connexion", "entrees"],
        [FactField.SoftwareType] = ["genre", "genres"],
        [FactField.SoftwareGenre] = ["genre", "genres", "type"],
    };

    private static readonly string[] Publishers = ["publisher", "publishers", "editeur", "editeurs", "developer", "developers", "developpeur"];

    /// <summary>Seul un langage de programmation remplit « Langage intégré », pas tout système d'exploitation.</summary>
    [GeneratedRegex(@"\b(BASIC|LOGO|FORTH|PASCAL)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ProgrammingLanguage();

    [GeneratedRegex(@"\b(19[4-9]|20[0-9])[0-9]\b")]
    private static partial Regex Year();

    [GeneratedRegex(@"\s*,(\s*,)*\s*")]
    private static partial Regex Commas();

    [GeneratedRegex(@"\s*\[[^\]]{1,20}\]")]
    private static partial Regex Notes();

    [GeneratedRegex(@"(?<=\d)\s?([KMG])B\b")]
    private static partial Regex EnglishSize();

    // Une IA locale lit souvent 4 000 jetons au plus, question et réponse comprises.
    private const int MaxTextLength = 100_000;

    /// <summary>Encadré puis texte de l'article, sans références ni mise en forme.</summary>
    public static string ReadText(string html)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var text = new StringBuilder();
        foreach (var part in document.QuerySelectorAll("tr, p, li").Where(part => part.QuerySelector("tr, p, li") is null
            && part.Closest(".navbox, .references, .reflist, .hatnote, .metadata, .toc") is null))
        {
            var line = part.LocalName == "tr"
                ? string.Join(" : ", part.Children.Select(TextOf).Where(cell => cell.Length > 0))
                : TextOf(part);
            if (line.Length > 0)
            {
                text.Append(line).Append('\n');
            }

            if (text.Length > MaxTextLength)
            {
                return text.ToString(0, MaxTextLength);
            }
        }

        return text.ToString();
    }

    public static FactSheet Read(string html, FactQuery query)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var rows = new Dictionary<string, string>();
        foreach (var row in document.QuerySelectorAll("[class*=infobox] tr"))
        {
            if (row.Children is [{ LocalName: "th" } label, { LocalName: "td" } value])
            {
                rows.TryAdd(Simplify(TextOf(label)), TextOf(value));
            }
        }

        var facts = new Dictionary<FactField, string>();
        foreach (var field in FactFields.For(query.Kind).Where(Labels.ContainsKey))
        {
            var labels = field == FactField.Manufacturer && query.Kind == HardwareKind.Software ? Publishers : Labels[field];
            var found = labels.Where(rows.ContainsKey).Select(label => rows[label]).Where(text => text.Length > 0).ToList();
            var text = field switch
            {
                // L'écran et la puce graphique décrivent ensemble l'affichage.
                FactField.Display => string.Join("; ", found.Distinct()),
                FactField.Year => found.Select(FirstYear).FirstOrDefault(year => year is not null),
                FactField.BuiltInLanguage => found.Find(ProgrammingLanguage().IsMatch),

                // Wikipédia ne donne le genre que des jeux. Les autres logiciels ont un « type » : traitement de texte, tableur.
                FactField.SoftwareType => found.Count > 0 ? GameIn(query) : null,
                FactField.Family => found.FirstOrDefault() ?? FamilyIn(document, query),
                FactField.Memory => found.Select(size => AppLanguage.IsEnglish ? size : EnglishSize().Replace(size, " $1o")).FirstOrDefault(),
                _ => found.FirstOrDefault(),
            };
            if (FactFields.Clean(field, text, query) is { } clean)
            {
                facts.Add(field, clean);
            }
        }

        return new FactSheet(facts);
    }

    /// <summary>« Le Canon V-20 est un ordinateur MSX » : la première phrase nomme la famille, si elle n'en nomme qu'une.</summary>
    private static string? FamilyIn(IDocument document, FactQuery query)
    {
        var text = document.QuerySelectorAll("p").Select(TextOf).FirstOrDefault(paragraph => paragraph.Length > 0);
        if (text is null || !query.Choices.TryGetValue(FactField.Family, out var families))
        {
            return null;
        }

        var end = text.IndexOf(". ", StringComparison.Ordinal);
        var words = $" {string.Join(' ', (end < 0 ? text : text[..end]).Split([' ', ',', '.', '(', ')', '\''], StringSplitOptions.RemoveEmptyEntries))} ";
        var found = families.Where(family => words.Contains($" {family} ", StringComparison.OrdinalIgnoreCase)).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    private static string? GameIn(FactQuery query) => query.Choices.TryGetValue(FactField.SoftwareType, out var types)
        ? types.FirstOrDefault(type => Simplify(type) is "jeu" or "jeux" or "jeu video" or "jeux video" or "game" or "games" or "video game")
        : null;

    /// <summary>Un article donne parfois une date par pays : la première sortie compte.</summary>
    private static string? FirstYear(string text) => Year().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal).FirstOrDefault();

    private static string TextOf(IElement cell)
    {
        foreach (var hidden in cell.QuerySelectorAll("style, script, sup.reference, .noprint, .sortkey, [style*='display:none'], [style*='display: none']").ToList())
        {
            hidden.Remove();
        }

        foreach (var line in cell.QuerySelectorAll("br, li, p").ToList())
        {
            line.Before(cell.Owner!.CreateTextNode(", "));
        }

        var text = Notes().Replace(cell.TextContent, string.Empty);
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Commas().Replace(text, ", ").Trim(' ', ',');
    }

    private static string Simplify(string text) => string.Concat(text.Replace('’', '\'').Normalize(NormalizationForm.FormD)
        .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant().Replace("(s)", string.Empty, StringComparison.Ordinal);
}
