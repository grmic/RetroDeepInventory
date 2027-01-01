using System.Globalization;
using System.Text.RegularExpressions;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search.Queries;

public enum QueryFieldType
{
    Text,
    Number,
    Date,
    YesOrNo,
    Choice,
}

public enum QueryOperator
{
    /// <summary>Le champ seul : il est renseigné, ou vaut « oui ».</summary>
    IsFilled,

    /// <summary>« : », contient un texte, ou est égal à un nombre, une date ou un choix.</summary>
    Matches,
    Equal,
    NotEqual,
    Less,
    Greater,
    LessOrEqual,
    GreaterOrEqual,
}

/// <summary>Valeur déjà vérifiée pour son champ.</summary>
/// <param name="Neutral">Forme gardée, la même dans toutes les langues.</param>
/// <param name="From">Texte, nombre, rang du choix, ou premier jour de la période.</param>
/// <param name="To">Dernier jour de la période, ou la même valeur que <paramref name="From"/>.</param>
public sealed record QueryValue(string Neutral, object From, object To);

/// <summary>Champ que l'on peut nommer dans une requête. La liste est fermée, et suit les colonnes des tableaux.</summary>
public sealed partial class QueryField
{
    public const string Yes = "yes";
    public const string No = "no";
    private static readonly string[] YesAndNo = [No, Yes];
    private static readonly HardwareKind[] EveryKind = Enum.GetValues<HardwareKind>();
    private static readonly IReadOnlyDictionary<TableColumn, string> NoTitles = new Dictionary<TableColumn, string>();
    private readonly Func<HardwareDraft, CellContext, IEnumerable<object?>> _read;

    private QueryField(string id, QueryFieldType type, params TableColumn[] columns)
    {
        Id = id;
        Type = type;
        Columns = columns;
        Choices = type == QueryFieldType.YesOrNo ? YesAndNo : [];
        Kinds = [.. EveryKind.Where(kind => TableColumns.For(kind).Any(columns.Contains))];
        Group = columns.Select(TableColumns.GroupOf).FirstOrDefault(group => group is not null);
        _read = (draft, context) => columns.Select(column => TableColumns.Read(column, draft, context));
    }

    private QueryField(
        string id, QueryFieldType type, PersonalData? group, HardwareKind[] kinds, Func<HardwareDraft, IEnumerable<object?>> read, params TableColumn[] columns)
        : this(id, type, columns)
    {
        Group = group;
        Kinds = kinds;
        _read = (draft, _) => read(draft);
    }

    public static IReadOnlyList<QueryField> All { get; } =
    [
        new("name", QueryFieldType.Text, TableColumn.Name),
        new("manufacturer", QueryFieldType.Text, TableColumn.Manufacturer),
        new("reference", QueryFieldType.Text, TableColumn.Reference),
        new("year", QueryFieldType.Number, TableColumn.Year),

        // Comme la recherche avec l'IA : la machine elle-même, la plate-forme d'un logiciel ou une machine compatible.
        new("machine", QueryFieldType.Text, null, EveryKind,
            draft => [draft.Family, draft.Platform, .. draft.Compatibilities.SelectMany(row => new[] { row.Family, row.Machine })], TableColumn.Family),
        new("type", QueryFieldType.Text, TableColumn.Category, TableColumn.PeripheralType, TableColumn.SoftwareType, TableColumn.WorkType),
        new("genre", QueryFieldType.Text, TableColumn.SoftwareGenre),
        new("platform", QueryFieldType.Text, TableColumn.Platform),
        new("authors", QueryFieldType.Text, TableColumn.Authors),
        new("edition", QueryFieldType.Text, TableColumn.Edition),
        new("pages", QueryFieldType.Number, TableColumn.PageCount),
        new("dimensions", QueryFieldType.Text, TableColumn.Dimensions),
        new("format", QueryFieldType.Choice, TableColumn.WorkFormat) { Choices = Enum.GetNames<WorkFormat>() },
        new("language", QueryFieldType.Text, TableColumn.SoftwareLanguage, TableColumn.Languages),
        new("complete", QueryFieldType.YesOrNo, TableColumn.IsComplete),
        new("missing", QueryFieldType.Text, TableColumn.MissingParts),
        new("connector", QueryFieldType.Text, TableColumn.Connector),
        new("processor", QueryFieldType.Text, TableColumn.Processor),
        new("memory", QueryFieldType.Text, TableColumn.Memory),
        new("display", QueryFieldType.Text, TableColumn.Display),
        new("sound", QueryFieldType.Text, TableColumn.Sound),
        new("ports", QueryFieldType.Text, TableColumn.Ports),
        new("builtin", QueryFieldType.Text, TableColumn.BuiltInLanguage),
        new("specs", QueryFieldType.Text, TableColumn.Specs),
        new("compatible", QueryFieldType.Text, null, [HardwareKind.Peripheral, HardwareKind.Software, HardwareKind.Work],
            draft => draft.Compatibilities.SelectMany(row => new[] { row.Family, row.Machine, row.OperatingSystem }), TableColumn.Compatibilities),
        new("keyboard", QueryFieldType.Text, TableColumn.KeyboardLayout),
        new("graphics", QueryFieldType.Text, TableColumn.GraphicsCard),
        new("system", QueryFieldType.Text, null, [HardwareKind.Machine, HardwareKind.Software],
            draft => [draft.OperatingSystem, .. draft.Compatibilities.Select(row => row.OperatingSystem)], TableColumn.OperatingSystem),
        new("storage", QueryFieldType.Text, TableColumn.Storage),
        new("battery", QueryFieldType.Text, TableColumn.Battery),
        new("batterycount", QueryFieldType.Number, TableColumn.BatteryCount),
        new("supply", QueryFieldType.YesOrNo, TableColumn.HasSupply),
        new("voltage", QueryFieldType.Text, TableColumn.SupplyVoltage),
        new("supplyconnector", QueryFieldType.Text, TableColumn.SupplyConnector),
        new("supplyreference", QueryFieldType.Text, TableColumn.SupplyReference),
        new("medium", QueryFieldType.Text, TableColumn.Medium),
        new("mediumcount", QueryFieldType.Number, TableColumn.MediumCount),
        new("mediumformat", QueryFieldType.Text, TableColumn.MediumFormat),
        new("scc", QueryFieldType.YesOrNo, TableColumn.HasSccChip),
        new("megarom", QueryFieldType.YesOrNo, TableColumn.IsMegaRom),
        new("version", QueryFieldType.Text, TableColumn.SoftwareVersion),
        new("original", QueryFieldType.YesOrNo, TableColumn.IsOriginalCopy),
        new("serial", QueryFieldType.Text, TableColumn.SerialNumber),
        new("working", QueryFieldType.Choice, TableColumn.Working)
        {
            Choices = Enum.GetNames<WorkingState>(), Blank = nameof(WorkingState.Unknown),
        },
        new("condition", QueryFieldType.Text, TableColumn.Condition),
        new("rarity", QueryFieldType.Choice, TableColumn.Rarity)
        {
            Choices = [.. Enum.GetValues<Rarity>().Where(rarity => rarity != Rarity.NotSpecified).Select(rarity => rarity.ToString())], IsOrdered = true,
        },
        new("box", QueryFieldType.YesOrNo, TableColumn.HasOriginalBox),
        new("boxcondition", QueryFieldType.Text, TableColumn.BoxCondition),
        new("manual", QueryFieldType.YesOrNo, TableColumn.HasOriginalManual),
        new("manualcondition", QueryFieldType.Text, TableColumn.ManualCondition),
        new("accessories", QueryFieldType.Text, TableColumn.Accessories),
        new("modifications", QueryFieldType.Text, TableColumn.Modifications),
        new("owner", QueryFieldType.Text, TableColumn.Owner),
        new("location", QueryFieldType.Text, TableColumn.Location),
        new("price", QueryFieldType.Number, TableColumn.PurchasePrice),
        new("currency", QueryFieldType.Text, TableColumn.PurchaseCurrency),
        new("purchased", QueryFieldType.Date, TableColumn.PurchaseDate),
        new("seller", QueryFieldType.Text, TableColumn.Seller),
        new("estimate", QueryFieldType.Number, TableColumn.EstimateLow, TableColumn.EstimateHigh),
        new("estimatedate", QueryFieldType.Date, TableColumn.EstimateDate),
        new("estimatecurrency", QueryFieldType.Text, TableColumn.EstimateCurrency),
        new("fault", QueryFieldType.Text, PersonalData.FreeTexts, [HardwareKind.Machine, HardwareKind.Peripheral, HardwareKind.Software],
            draft => draft.Faults.Where(fault => !fault.IsResolved).Select(fault => fault.Problem)),
        new("upkeep", QueryFieldType.Text, TableColumn.Upkeep),
        new("lent", QueryFieldType.YesOrNo, PersonalData.People, EveryKind, draft => [draft.Loans.Any(loan => loan.ReturnedOn is null) ? Yes : No]),
        new("borrower", QueryFieldType.Text, TableColumn.LentTo),
        new("sold", QueryFieldType.YesOrNo, null, EveryKind, draft => [draft.Sale is null ? No : Yes]) { IsAboutSale = true },
        new("solddate", QueryFieldType.Date, TableColumn.SoldOn) { IsAboutSale = true },
        new("saleprice", QueryFieldType.Number, TableColumn.SalePrice) { IsAboutSale = true },
        new("salefees", QueryFieldType.Number, TableColumn.SaleFees) { IsAboutSale = true },
        new("salecurrency", QueryFieldType.Text, TableColumn.SaleCurrency) { IsAboutSale = true },
        new("buyer", QueryFieldType.Text, TableColumn.Buyer) { IsAboutSale = true },
        new("notes", QueryFieldType.Text, TableColumn.Notes),
        new("photo", QueryFieldType.YesOrNo, null, EveryKind, draft => [Has(draft, AttachmentKind.Photo)]),
        new("document", QueryFieldType.YesOrNo, PersonalData.Files, EveryKind, draft => [Has(draft, AttachmentKind.Document)]),
        new("personal", QueryFieldType.YesOrNo, PersonalData.Records, EveryKind, draft => [draft.IsPersonal ? Yes : No], TableColumn.IsPersonal),
        new("entered", QueryFieldType.Date, TableColumn.EnteredOn),
        new("updated", QueryFieldType.Date, TableColumn.UpdatedOn),
    ];

    /// <summary>Nom gardé dans une adresse ou une requête enregistrée. Il ne change jamais.</summary>
    public string Id { get; }

    public QueryFieldType Type { get; }

    public IReadOnlyList<TableColumn> Columns { get; }

    public IReadOnlyList<HardwareKind> Kinds { get; }

    /// <summary>Groupe de données personnelles, ou <see langword="null"/>.</summary>
    public PersonalData? Group { get; }

    /// <summary>Identifiants des valeurs possibles d'un champ à choix ou oui/non.</summary>
    public IReadOnlyList<string> Choices { get; private init; }

    /// <summary>Les choix ont un ordre, comme la rareté : « rareté&gt;=rare » a un sens.</summary>
    private bool IsOrdered { get; init; }

    /// <summary>Choix qui veut dire « non renseigné ».</summary>
    private string? Blank { get; init; }

    /// <summary>Nommer ce champ montre aussi les objets vendus, cachés sinon.</summary>
    internal bool IsAboutSale { get; private init; }

    /// <summary>Clé de la traduction d'une valeur. « Oui » et « non » servent à tous les champs.</summary>
    public string ValueKey(string value) => Type == QueryFieldType.YesOrNo ? value : $"{Id}.{value}";

    public bool Accepts(QueryOperator used) => used is not (QueryOperator.Less or QueryOperator.Greater or QueryOperator.LessOrEqual or QueryOperator.GreaterOrEqual)
        || IsOrdered || Type is QueryFieldType.Number or QueryFieldType.Date;

    /// <summary>Valeurs neutres d'une fiche, sans les cases vides.</summary>
    internal IEnumerable<object> Read(HardwareDraft draft, CellContext context) =>
        _read(draft, context).OfType<object>().Where(value => value is not string text || !string.IsNullOrWhiteSpace(text));

    internal static CellContext CreateContext(IReadOnlyList<Condition> conditions) => CellContext.Create(new TableTexts
    {
        Title = string.Empty,
        Language = string.Empty,
        Columns = NoTitles,
        Working = Enum.GetValues<WorkingState>().ToDictionary(state => state, state => state.ToString()),
        WorkFormats = Enum.GetValues<WorkFormat>().ToDictionary(format => format, format => format.ToString()),
        Rarity = Enum.GetValues<Rarity>().ToDictionary(rarity => rarity, rarity => rarity.ToString()),
        Yes = Yes,
        No = No,
        Photo = string.Empty,
        Absent = "-",
    }, conditions);

    /// <returns><see langword="null"/> si le champ n'accepte pas cette valeur.</returns>
    internal QueryValue? ReadValue(string text, QueryVocabulary words)
    {
        switch (Type)
        {
            case QueryFieldType.Text:
                return text.Any(char.IsControl) ? null : new QueryValue(text, SearchText.Fold(text), text);
            case QueryFieldType.Number:
                if (!Number().IsMatch(text))
                {
                    return null;
                }

                var number = decimal.Parse(GroupMark().Replace(text, string.Empty).Replace(',', '.'), CultureInfo.InvariantCulture);
                return new QueryValue(number.ToString(CultureInfo.InvariantCulture), number, number);
            case QueryFieldType.Date:
                return ReadPeriod(text);
            default:
                return words.FindValue(this, text) is { } value ? new QueryValue(value, RankOf(value), RankOf(value)) : null;
        }
    }

    internal bool Matches(HardwareDraft draft, CellContext context, QueryOperator used, QueryValue? value)
    {
        var found = Read(draft, context);
        return used switch
        {
            QueryOperator.IsFilled => found.Any(cell => Type == QueryFieldType.YesOrNo ? cell.Equals(Yes) : !cell.Equals(Blank)),
            QueryOperator.NotEqual => !found.Any(cell => Matches(cell, QueryOperator.Equal, value!)),
            _ => found.Any(cell => Matches(cell, used, value!)),
        };
    }

    /// <summary>Valeur qui sert au tri, ou <see langword="null"/>.</summary>
    internal IComparable? SortKey(HardwareDraft draft, CellContext context) => Read(draft, context).Select(ToComparable).FirstOrDefault();

    private bool Matches(object cell, QueryOperator used, QueryValue value)
    {
        if (Type == QueryFieldType.Text)
        {
            var text = SearchText.Fold((string)cell);
            var wanted = (string)value.From;
            return used == QueryOperator.Equal ? text.Trim() == wanted : text.Contains(wanted, StringComparison.Ordinal);
        }

        var (toStart, toEnd) = (ToComparable(cell).CompareTo(value.From), ToComparable(cell).CompareTo(value.To));
        return used switch
        {
            QueryOperator.Less => toStart < 0,
            QueryOperator.Greater => toEnd > 0,
            QueryOperator.LessOrEqual => toEnd <= 0,
            QueryOperator.GreaterOrEqual => toStart >= 0,
            _ => toStart >= 0 && toEnd <= 0,
        };
    }

    private IComparable ToComparable(object cell) => cell switch
    {
        int number => (decimal)number,
        string choice when Choices.Count > 0 => RankOf(choice),
        _ => (IComparable)cell,
    };

    private int RankOf(string choice) => Choices.TakeWhile(known => known != choice).Count();

    private static string Has(HardwareDraft draft, AttachmentKind kind) => draft.Attachments.Any(file => file.Kind == kind) ? Yes : No;

    /// <summary>Une année, un mois ou un jour. Le format 5/6/1985 est refusé : il se lit de deux façons selon le pays.</summary>
    private static QueryValue? ReadPeriod(string text)
    {
        var match = Period().Match(text);
        if (!match.Success)
        {
            match = DayFirst().Match(text);
        }

        int Part(string name) => match.Groups[name] is { Success: true } part ? int.Parse(part.Value, CultureInfo.InvariantCulture) : 0;
        var (year, month, day) = (Part("year"), Part("month"), Part("day"));
        var hasMonth = match.Groups["month"].Success;
        var hasDay = match.Groups["day"].Success;
        if (!match.Success || year == 0 || (hasMonth && month is < 1 or > 12) || (hasDay && (day < 1 || day > DateTime.DaysInMonth(year, month))))
        {
            return null;
        }

        var from = new DateOnly(year, hasMonth ? month : 1, hasDay ? day : 1);
        var to = hasDay ? from : hasMonth ? from.AddDays(DateTime.DaysInMonth(year, month) - 1) : new DateOnly(year, 12, 31);
        return new QueryValue(from.ToString(hasDay ? "yyyy-MM-dd" : hasMonth ? "yyyy-MM" : "yyyy", CultureInfo.InvariantCulture), from, to);
    }

    // Au plus deux décimales : « 1,234 » vaut mille en anglais et un en français.
    [GeneratedRegex(@"^([0-9]{1,9}|[0-9]{1,3}(['’\s][0-9]{3}){1,2})([.,][0-9]{1,2})?$")]
    private static partial Regex Number();

    [GeneratedRegex(@"['’\s]")]
    private static partial Regex GroupMark();

    [GeneratedRegex("^(?<year>[0-9]{4})(-(?<month>[0-9]{1,2})(-(?<day>[0-9]{1,2}))?)?$")]
    private static partial Regex Period();

    [GeneratedRegex(@"^(?<day>[0-9]{1,2})\.(?<month>[0-9]{1,2})\.(?<year>[0-9]{4})$")]
    private static partial Regex DayFirst();
}
