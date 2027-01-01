using System.Collections.Concurrent;
using System.Globalization;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Champ montré dans l'aide.</summary>
/// <param name="Words">Mot à écrire et synonymes.</param>
/// <param name="Label">Ce qu'il contient.</param>
/// <param name="Values">Genre de valeur, ou valeurs possibles.</param>
public sealed record QueryFieldHelp(string Words, string Label, string? Values);

/// <summary>Requête gardée, prête à afficher.</summary>
/// <param name="Id">Identifiant.</param>
/// <param name="Name">Nom choisi par la personne.</param>
/// <param name="Text">Texte à mettre dans le champ de recherche, dans la langue de l'interface.</param>
/// <param name="Filter">Requête lue, ou <see langword="null"/> si elle ne convient pas à cette partie de la collection.</param>
/// <param name="Problem">Ce qui empêche de l'utiliser ici.</param>
public sealed record SavedQueryLine(Guid Id, string Name, string Text, HardwareFilter? Filter, string? Problem)
{
    public bool IsUsable => Filter is not null;

    public string Tip => Problem is null ? Text : $"{Text}\n{Problem}";

    public string DeleteLabel => Texts.Format("Query_Delete", Name);
}

/// <summary>
/// Mots et messages des requêtes. Chaque langue donne les siens dans son fichier de textes, séparés par « ; » : le premier
/// est affiché, les autres sont acceptés. L'anglais est accepté dans toutes les langues.
/// </summary>
public static class QueryLabels
{
    /// <summary>Bouton des requêtes gardées.</summary>
    public const string Star = "★";

    private const char Separator = ';';
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly ConcurrentDictionary<string, QueryVocabulary> Known = new();

    /// <summary>Requêtes montrées comme exemples. Elles sont traduites comme toute requête gardée.</summary>
    private static readonly Dictionary<HardwareKind, string[]> Examples = new()
    {
        [HardwareKind.Machine] =
        [
            "machine:MSX and not estimate", "year<1985 and box sort:year+", "working:NotWorking and (manufacturer:Commodore or manufacturer:Atari)",
            "estimate>=200 sort:estimate-", "rarity>=Rare and not photo",
        ],
        [HardwareKind.Peripheral] =
        [
            "machine:MSX and not estimate", "manufacturer:Philips and working:Working", "not supply and voltage", "purchased>=2025 sort:purchased-", "not photo",
        ],
        [HardwareKind.Software] =
        [
            "machine:MSX and not estimate", "manufacturer:Konami and not original", "manufacturer:Konami and year<=1986 sort:year+", "box and not estimate", "not photo",
        ],
        [HardwareKind.Work] =
        [
            "type:magazine and machine:Amiga", "format:Paper and not complete", "year<1990 and not language sort:year+", "pages>=200 sort:pages-", "not photo",
        ],
    };

    private static readonly Dictionary<string, string> FieldKeys = new()
    {
        ["name"] = "Query_FieldName",
        ["manufacturer"] = "Query_FieldManufacturer",
        ["reference"] = "Query_FieldReference",
        ["year"] = "Query_FieldYear",
        ["machine"] = "Query_FieldMachine",
        ["type"] = "Query_FieldType",
        ["genre"] = "Query_FieldGenre",
        ["platform"] = "Query_FieldPlatform",
        ["authors"] = "Query_FieldAuthors",
        ["edition"] = "Query_FieldEdition",
        ["pages"] = "Query_FieldPages",
        ["dimensions"] = "Query_FieldDimensions",
        ["format"] = "Query_FieldFormat",
        ["language"] = "Query_FieldLanguage",
        ["complete"] = "Query_FieldComplete",
        ["missing"] = "Query_FieldMissing",
        ["connector"] = "Query_FieldConnector",
        ["processor"] = "Query_FieldProcessor",
        ["memory"] = "Query_FieldMemory",
        ["display"] = "Query_FieldDisplay",
        ["sound"] = "Query_FieldSound",
        ["ports"] = "Query_FieldPorts",
        ["builtin"] = "Query_FieldBuiltIn",
        ["specs"] = "Query_FieldSpecs",
        ["compatible"] = "Query_FieldCompatible",
        ["keyboard"] = "Query_FieldKeyboard",
        ["graphics"] = "Query_FieldGraphics",
        ["system"] = "Query_FieldSystem",
        ["storage"] = "Query_FieldStorage",
        ["battery"] = "Query_FieldBattery",
        ["batterycount"] = "Query_FieldBatteryCount",
        ["supply"] = "Query_FieldSupply",
        ["voltage"] = "Query_FieldVoltage",
        ["supplyconnector"] = "Query_FieldSupplyConnector",
        ["supplyreference"] = "Query_FieldSupplyReference",
        ["medium"] = "Query_FieldMedium",
        ["mediumcount"] = "Query_FieldMediumCount",
        ["mediumformat"] = "Query_FieldMediumFormat",
        ["scc"] = "Query_FieldScc",
        ["megarom"] = "Query_FieldMegaRom",
        ["version"] = "Query_FieldVersion",
        ["original"] = "Query_FieldOriginal",
        ["serial"] = "Query_FieldSerial",
        ["working"] = "Query_FieldWorking",
        ["condition"] = "Query_FieldCondition",
        ["rarity"] = "Query_FieldRarity",
        ["box"] = "Query_FieldBox",
        ["boxcondition"] = "Query_FieldBoxCondition",
        ["manual"] = "Query_FieldManual",
        ["manualcondition"] = "Query_FieldManualCondition",
        ["accessories"] = "Query_FieldAccessories",
        ["modifications"] = "Query_FieldModifications",
        ["owner"] = "Query_FieldOwner",
        ["location"] = "Query_FieldLocation",
        ["price"] = "Query_FieldPrice",
        ["currency"] = "Query_FieldCurrency",
        ["purchased"] = "Query_FieldPurchased",
        ["seller"] = "Query_FieldSeller",
        ["estimate"] = "Query_FieldEstimate",
        ["estimatedate"] = "Query_FieldEstimateDate",
        ["estimatecurrency"] = "Query_FieldEstimateCurrency",
        ["fault"] = "Query_FieldFault",
        ["upkeep"] = "Query_FieldUpkeep",
        ["lent"] = "Query_FieldLent",
        ["borrower"] = "Query_FieldBorrower",
        ["sold"] = "Query_FieldSold",
        ["solddate"] = "Query_FieldSoldDate",
        ["saleprice"] = "Query_FieldSalePrice",
        ["salefees"] = "Query_FieldSaleFees",
        ["salecurrency"] = "Query_FieldSaleCurrency",
        ["buyer"] = "Query_FieldBuyer",
        ["notes"] = "Query_FieldNotes",
        ["photo"] = "Query_FieldPhoto",
        ["document"] = "Query_FieldDocument",
        ["personal"] = "Query_FieldPersonal",
        ["entered"] = "Query_FieldEntered",
        ["updated"] = "Query_FieldUpdated",
    };

    private static readonly Dictionary<QueryLogic, string> LogicKeys = new()
    {
        [QueryLogic.And] = "Query_And",
        [QueryLogic.Or] = "Query_Or",
        [QueryLogic.Not] = "Query_Not",
        [QueryLogic.Sort] = "Query_Sort",
    };

    private static readonly Dictionary<string, string> ValueKeys = new()
    {
        ["yes"] = "Query_ValueYes",
        ["no"] = "Query_ValueNo",
        ["format.Paper"] = "Query_ValuePaper",
        ["format.Digital"] = "Query_ValueDigital",
        ["working.Unknown"] = "Query_ValueUntested",
        ["working.Working"] = "Query_ValueWorks",
        ["working.PartlyWorking"] = "Query_ValuePartly",
        ["working.NotWorking"] = "Query_ValueBroken",
        ["rarity.No"] = "Query_ValueCommon",
        ["rarity.Yes"] = "Query_ValueUncommon",
        ["rarity.Rare"] = "Query_ValueRare",
        ["rarity.VeryRare"] = "Query_ValueVeryRare",
        ["rarity.Unobtainable"] = "Query_ValueUnobtainable",
    };

    /// <summary>Mots compris dans la langue de l'interface.</summary>
    public static QueryVocabulary Words => Known.GetOrAdd(
        CultureInfo.CurrentUICulture.Name, _ => new QueryVocabulary(ListOf(CultureInfo.CurrentUICulture), ListOf(English)));

    /// <summary>Ce que contient le champ de recherche pour ce filtre.</summary>
    public static string? Write(HardwareFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return filter.Query is { } query
            ? $"{CollectionQuery.Prefix} {query.ToDisplay(Words)}{(filter.Words is { } words ? $" | {words}" : null)}"
            : filter.Words;
    }

    /// <summary>Requêtes gardées, lues pour une partie de la collection.</summary>
    /// <param name="saved">Requêtes de la collection.</param>
    /// <param name="kind">Partie de la collection.</param>
    /// <param name="seesPersonalData">
    /// Sans cela, seules restent celles qui servent ici et n'ont pas de mots libres : le nom et le texte des autres pourraient citer une donnée personnelle.
    /// </param>
    public static IReadOnlyList<SavedQueryLine> LinesOf(IEnumerable<SavedQuery> saved, HardwareKind kind, bool seesPersonalData = true) =>
        [.. saved.Select(entry => LineOf(entry, kind, seesPersonalData)).Where(line => seesPersonalData || line.Filter is { Words: null })];

    public static string Describe(SavedQueryOutcome outcome, string name) => outcome switch
    {
        SavedQueryOutcome.Added => Texts.Format("Query_Added", name.Trim()),
        SavedQueryOutcome.Replaced => Texts.Format("Query_Replaced", name.Trim()),
        SavedQueryOutcome.TooLong => Texts.Format("Query_TooLong", CollectionQuery.MaxLength),
        _ => Texts.Format("List_InvalidName", ReferenceEntry.MaxNameLength),
    };

    private static SavedQueryLine LineOf(SavedQuery entry, HardwareKind kind, bool seesPersonalData)
    {
        var text = $"{CollectionQuery.Prefix} {entry.Query}";
        string? problem = null;

        // Une requête d'une autre partie de la collection s'affiche quand même dans la langue de l'interface.
        foreach (var candidate in Enum.GetValues<HardwareKind>().OrderBy(other => other != kind))
        {
            try
            {
                var filter = CollectionQuery.Read(text, candidate, Words, seesPersonalData);
                return new SavedQueryLine(entry.Id, entry.Name, filter.Query is null ? text : Write(filter)!, candidate == kind ? filter : null, problem);
            }
            catch (QueryException refused)
            {
                problem ??= Describe(refused, kind, seesPersonalData);
            }
        }

        return new SavedQueryLine(entry.Id, entry.Name, text, null, problem);
    }

    public static IReadOnlyList<string> ExamplesFor(HardwareKind kind, bool seesPersonalData = true)
    {
        var examples = new List<string>();
        foreach (var example in Examples[kind])
        {
            try
            {
                examples.Add(Write(CollectionQuery.Read($"{CollectionQuery.Prefix}{example}", kind, Words, seesPersonalData))!);
            }
            catch (QueryException problem) when (problem.Problem == QueryProblem.PersonalField)
            {
                // Ce compte ne pourrait pas l'essayer.
            }
        }

        return examples;
    }

    public static string Signs => Texts.Format(
        "Query_HelpSigns", Words.WordOf(QueryLogic.Not), WordOf("year"), Words.WordOf(QueryLogic.And), Words.WordOf(QueryLogic.Or),
        Words.WordOf(QueryLogic.Sort), WordOf("year"));

    public static IReadOnlyList<QueryFieldHelp> FieldsFor(HardwareKind kind, bool seesPersonalData = true) =>
        [.. QueryField.All.Where(field => field.Kinds.Contains(kind) && (seesPersonalData || field.Group is null)).Select(field => new QueryFieldHelp(
            string.Join(", ", Words.WordsOf(field)),
            LabelOf(field, kind),
            field.Type switch
            {
                QueryFieldType.Number => Texts.Get("Query_HelpNumber"),
                QueryFieldType.Date => Texts.Get("Query_HelpDate"),
                _ => field.Choices.Count > 0 ? ValuesOf(field) : null,
            }))];

    public static string LabelOf(QueryField field, HardwareKind kind)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.Id switch
        {
            "machine" => Texts.Get("Query_HelpMachine"),
            "estimate" => Texts.Get("Query_HelpEstimate"),
            "fault" => Texts.Get("Query_HelpFault"),
            "lent" => Texts.Get("Query_HelpLent"),
            "sold" => Texts.Get("Query_HelpSold"),
            "photo" => Texts.Get("Query_HelpPhoto"),
            "document" => Texts.Get("Query_HelpDocument"),
            "system" => Texts.Get("Hardware_OperatingSystem"),
            _ => TableLabels.ColumnLabel(field.Columns.First(column => TableColumns.For(kind).Contains(column)), kind),
        };
    }

    public static string Describe(QueryException refused, HardwareKind kind, bool seesPersonalData = true)
    {
        ArgumentNullException.ThrowIfNull(refused);
        var text = refused.Text ?? string.Empty;
        var word = refused.Field is { } field ? Words.WordOf(field) : string.Empty;
        return refused.Problem switch
        {
            QueryProblem.TooLong => Texts.Format("Query_TooLong", CollectionQuery.MaxLength),
            QueryProblem.Empty => Texts.Format("Query_Empty", ExamplesFor(kind, seesPersonalData)[0]),
            QueryProblem.UnknownField => Texts.Format("Query_UnknownField", text),
            QueryProblem.FieldNotHere => Texts.Format("Query_FieldNotHere", text),
            QueryProblem.PersonalField => Texts.Format("Query_PersonalField", text),
            QueryProblem.OperatorNotAllowed => Texts.Format("Query_OperatorNotAllowed", text, word),
            QueryProblem.ValueExpected => Texts.Format("Query_ValueExpected", text),
            QueryProblem.InvalidValue => refused.Field!.Type switch
            {
                QueryFieldType.Number => Texts.Format("Query_InvalidNumber", text, word),
                QueryFieldType.Date => Texts.Format("Query_InvalidDate", text, word),
                QueryFieldType.Text => Texts.Format("Query_InvalidText", word),
                _ => Texts.Format("Query_InvalidChoice", text, word, ValuesOf(refused.Field)),
            },
            QueryProblem.ConditionExpected => Texts.Format("Query_ConditionExpected", text),
            QueryProblem.UnexpectedText => Texts.Format("Query_UnexpectedText", text),
            QueryProblem.UnclosedQuote => Texts.Get("Query_UnclosedQuote"),
            QueryProblem.UnclosedParenthesis => Texts.Get("Query_UnclosedParenthesis"),
            QueryProblem.TooDeep => Texts.Get("Query_TooDeep"),
            QueryProblem.TooManyConditions => Texts.Get("Query_TooManyConditions"),
            _ => Texts.Format("Query_InvalidSort", Words.WordOf(QueryLogic.Sort), WordOf("year")),
        };
    }

    private static string WordOf(string id) => Words.WordOf(QueryField.All.First(field => field.Id == id));

    private static string ValuesOf(QueryField field) => string.Join(", ", field.Choices.Select(value => Words.WordOf(field, value)));

    private static QueryWordList ListOf(CultureInfo culture)
    {
        IReadOnlyList<string> Read(string key) => Texts.Resources.GetString(key, culture)!.Split(Separator);
        return new QueryWordList(
            FieldKeys.ToDictionary(entry => entry.Key, entry => Read(entry.Value)),
            LogicKeys.ToDictionary(entry => entry.Key, entry => Read(entry.Value)),
            ValueKeys.ToDictionary(entry => entry.Key, entry => Read(entry.Value)));
    }
}
