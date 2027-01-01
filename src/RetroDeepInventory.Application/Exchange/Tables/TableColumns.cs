using System.Globalization;
using System.Text.RegularExpressions;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange.Tables;

public enum TableColumn
{
    Name,
    Manufacturer,
    Reference,
    Year,
    Family,
    Category,
    PeripheralType,
    SoftwareType,
    SoftwareGenre,
    Platform,
    WorkType,
    Authors,
    Edition,
    PageCount,
    Dimensions,
    WorkFormat,
    Languages,
    IsComplete,
    MissingParts,
    Connector,
    Processor,
    Memory,
    Display,
    Sound,
    Ports,
    BuiltInLanguage,
    Specs,
    Compatibilities,
    KeyboardLayout,
    GraphicsCard,
    OperatingSystem,
    Storage,
    Battery,
    BatteryCount,
    HasSupply,
    SupplyVoltage,
    SupplyConnector,
    SupplyReference,
    Medium,
    MediumCount,
    MediumFormat,
    HasSccChip,
    IsMegaRom,
    SoftwareVersion,
    SoftwareLanguage,
    IsOriginalCopy,
    SerialNumber,
    Working,
    Condition,
    Rarity,
    HasOriginalBox,
    BoxCondition,
    HasOriginalManual,
    ManualCondition,
    Accessories,
    Modifications,
    Owner,
    Location,
    PurchasePrice,
    PurchaseCurrency,
    PurchaseDate,
    Seller,
    EstimateDate,
    EstimateLow,
    EstimateHigh,
    EstimateCurrency,
    Upkeep,
    LentTo,
    SoldOn,
    SalePrice,
    SaleFees,
    SaleCurrency,
    Buyer,
    Notes,
    IsPersonal,
    EnteredOn,
    UpdatedOn,
}

/// <summary>Ce qu'il faut pour écrire ou lire une cellule.</summary>
internal sealed record CellContext(
    TableTexts Texts, IReadOnlyDictionary<Guid, string> ConditionNames, IReadOnlyDictionary<string, Guid> ConditionIds)
{
    public static CellContext Create(TableTexts texts, IReadOnlyList<Condition> known) => new(
        texts, known.ToDictionary(entry => entry.Id, entry => entry.Name), known.ToDictionary(entry => entry.NormalizedName, entry => entry.Id));
}

/// <summary>Colonnes possibles d'un tableau : une ligne par fiche.</summary>
public static partial class TableColumns
{
    private const string Separator = " | ";
    private const HardwareKind Machine = HardwareKind.Machine;
    private const HardwareKind Peripheral = HardwareKind.Peripheral;
    private const HardwareKind Software = HardwareKind.Software;
    private const HardwareKind Work = HardwareKind.Work;
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "d.M.yyyy", "d/M/yyyy"];

    private static readonly Dictionary<TableColumn, Rule> Rules = new()
    {
        [TableColumn.Name] = new(draft => draft.Name, (draft, text) => draft with { Name = text }),
        [TableColumn.Manufacturer] = new(draft => draft.Manufacturer, (draft, text) => draft with { Manufacturer = text }),
        [TableColumn.Year] = new(draft => draft.Year, (draft, text) => draft with { Year = ToInteger(text) }),
        [TableColumn.Family] = new(draft => draft.Family, (draft, text) => draft with { Family = text }, null, Machine, Peripheral),
        [TableColumn.Category] = new(draft => draft.Category, (draft, text) => draft with { Category = text }, null, Machine),
        [TableColumn.PeripheralType] = new(draft => draft.PeripheralType, (draft, text) => draft with { PeripheralType = text }, null, Peripheral),
        [TableColumn.SoftwareType] = new(draft => draft.SoftwareType, (draft, text) => draft with { SoftwareType = text }, null, Software),
        [TableColumn.SoftwareGenre] = new(draft => draft.SoftwareGenre, (draft, text) => draft with { SoftwareGenre = text }, null, Software),
        [TableColumn.Platform] = new(draft => draft.Platform, (draft, text) => draft with { Platform = text }, null, Software),
        [TableColumn.WorkType] = new(draft => draft.WorkType, (draft, text) => draft with { WorkType = text }, null, Work),
        [TableColumn.Authors] = new(draft => draft.Authors, (draft, text) => draft with { Authors = text }, null, Work),
        [TableColumn.Edition] = new(draft => draft.Edition, (draft, text) => draft with { Edition = text }, null, Work),
        [TableColumn.PageCount] = new(draft => draft.PageCount, (draft, text) => draft with { PageCount = ToInteger(text) }, null, Work),
        [TableColumn.Dimensions] = new(draft => draft.Dimensions, (draft, text) => draft with { Dimensions = text }, null, Work),
        [TableColumn.WorkFormat] = new(
            (draft, context) => draft.WorkFormat is { } format ? context.Texts.WorkFormats[format] : null,
            (draft, text, context) => draft with { WorkFormat = Find(context.Texts.WorkFormats, text) }, null, Work),
        [TableColumn.Languages] = new(draft => draft.Languages, (draft, text) => draft with { Languages = WorkLanguages.Join([text]) }, null, Work),
        [TableColumn.IsComplete] = new(
            (draft, context) => draft.IsComplete is { } isComplete ? YesOrNo(isComplete, context) : null,
            (draft, text, context) => draft with { IsComplete = ToBoolean(text, context) }, null, Work),
        [TableColumn.MissingParts] = new(
            draft => draft.MissingParts, (draft, text) => draft with { MissingParts = text }, PersonalData.FreeTexts, Work),
        [TableColumn.Connector] = new(draft => draft.Connector, (draft, text) => draft with { Connector = text }, null, Peripheral),
        [TableColumn.Processor] = new(draft => draft.Processor, (draft, text) => draft with { Processor = text }, null, Machine),
        [TableColumn.Memory] = new(draft => draft.Memory, (draft, text) => draft with { Memory = text }, null, Machine),
        [TableColumn.Display] = new(draft => draft.Display, (draft, text) => draft with { Display = text }, null, Machine, Peripheral),
        [TableColumn.Sound] = new(draft => draft.Sound, (draft, text) => draft with { Sound = text }, null, Machine, Peripheral),
        [TableColumn.Ports] = new(draft => draft.Ports, (draft, text) => draft with { Ports = text }, null, Machine, Peripheral),
        [TableColumn.BuiltInLanguage] = new(draft => draft.BuiltInLanguage, (draft, text) => draft with { BuiltInLanguage = text }, null, Machine),
        [TableColumn.Specs] = new(
            draft => Join(draft.Specs.Select(spec => $"{spec.Name}: {spec.Value}")),
            (draft, text) => draft with { Specs = [.. Split(text).Select(ToSpec)] }),
        [TableColumn.Compatibilities] = new(
            draft => Join(draft.Compatibilities.Select(ToText)),
            (draft, text) => draft with { Compatibilities = [.. Split(text).Select(part => ToCompatibility(part, draft.Kind))] },
            null, Peripheral, Software, Work),
        [TableColumn.KeyboardLayout] = new(draft => draft.KeyboardLayout, (draft, text) => draft with { KeyboardLayout = text }, null, Machine, Peripheral),
        [TableColumn.GraphicsCard] = new(draft => draft.GraphicsCard, (draft, text) => draft with { GraphicsCard = text }, null, Machine),
        [TableColumn.OperatingSystem] = new(draft => draft.OperatingSystem, (draft, text) => draft with { OperatingSystem = text }, null, Machine),
        [TableColumn.Storage] = new(
            draft => Join(draft.Storages.Select(row => $"{row.Type} > {row.Interface} > {row.Capacity}".TrimEnd(' ', '>'))),
            (draft, text) => draft with { Storages = [.. Split(text).Select(ToStorage)] }, null, Machine, Peripheral),
        [TableColumn.Battery] = new(draft => draft.Battery, (draft, text) => draft with { Battery = text }, null, Machine, Peripheral),
        [TableColumn.BatteryCount] = new(draft => draft.BatteryCount, (draft, text) => draft with { BatteryCount = ToInteger(text) }, null, Machine, Peripheral),
        [TableColumn.HasSupply] = new(
            (draft, context) => PowerSupply.IsDescribed(draft) ? YesOrNo(draft.HasSupply, context) : null,
            (draft, text, context) => draft with { HasSupply = ToBoolean(text, context) }, null, Machine, Peripheral),
        [TableColumn.SupplyVoltage] = new(draft => draft.SupplyVoltage, (draft, text) => draft with { SupplyVoltage = text }, null, Machine, Peripheral),
        [TableColumn.SupplyConnector] = new(draft => draft.SupplyConnector, (draft, text) => draft with { SupplyConnector = text }, null, Machine, Peripheral),
        [TableColumn.SupplyReference] = new(draft => draft.SupplyReference, (draft, text) => draft with { SupplyReference = text }, null, Machine, Peripheral),
        [TableColumn.Medium] = new(draft => draft.Medium, (draft, text) => draft with { Medium = text }, null, Software),
        [TableColumn.MediumCount] = new(draft => draft.MediumCount, (draft, text) => draft with { MediumCount = ToInteger(text) }, null, Software),
        [TableColumn.MediumFormat] = new(draft => draft.MediumFormat, (draft, text) => draft with { MediumFormat = text }, null, Software),
        [TableColumn.HasSccChip] = new(
            (draft, context) => MsxCartridge.Is(draft) ? YesOrNo(draft.HasSccChip, context) : null,
            (draft, text, context) => draft with { HasSccChip = ToBoolean(text, context) }, null, Software),
        [TableColumn.IsMegaRom] = new(
            (draft, context) => MsxCartridge.Is(draft) ? YesOrNo(draft.IsMegaRom, context) : null,
            (draft, text, context) => draft with { IsMegaRom = ToBoolean(text, context) }, null, Software),
        [TableColumn.SoftwareVersion] = new(draft => draft.SoftwareVersion, (draft, text) => draft with { SoftwareVersion = text }, null, Software),
        [TableColumn.SoftwareLanguage] = new(draft => draft.SoftwareLanguage, (draft, text) => draft with { SoftwareLanguage = text }, null, Software),
        [TableColumn.IsOriginalCopy] = new(
            (draft, context) => draft.IsOriginalCopy is { } isOriginal ? YesOrNo(isOriginal, context) : null,
            (draft, text, context) => draft with { IsOriginalCopy = ToBoolean(text, context) }, null, Software),
        [TableColumn.Reference] = new(draft => draft.Reference, (draft, text) => draft with { Reference = text }),
        [TableColumn.SerialNumber] = new(draft => draft.SerialNumber, (draft, text) => draft with { SerialNumber = text }, PersonalData.SerialNumbers, Machine, Peripheral, Software),
        [TableColumn.Working] = new(
            (draft, context) => context.Texts.Working[draft.Working],
            (draft, text, context) => draft with { Working = Find(context.Texts.Working, text) }, null, Machine, Peripheral, Software),
        [TableColumn.Condition] = new(
            (draft, context) => ConditionName(draft.ConditionId, context),
            (draft, text, context) => draft with { ConditionId = ConditionId(text, context) }),
        [TableColumn.Rarity] = new(
            (draft, context) => draft.Rarity == Rarity.NotSpecified ? null : context.Texts.Rarity[draft.Rarity],
            (draft, text, context) => draft with { Rarity = Find(context.Texts.Rarity, text) }),
        [TableColumn.HasOriginalBox] = new(
            (draft, context) => YesOrNo(draft.HasOriginalBox, context),
            (draft, text, context) => draft with { HasOriginalBox = ToBoolean(text, context) }, null, Machine, Peripheral, Software),
        [TableColumn.BoxCondition] = new(
            (draft, context) => ConditionName(draft.BoxConditionId, context),
            (draft, text, context) => draft with { BoxConditionId = ConditionId(text, context) }, null, Machine, Peripheral, Software),
        [TableColumn.HasOriginalManual] = new(
            (draft, context) => YesOrNo(draft.HasOriginalManual, context),
            (draft, text, context) => draft with { HasOriginalManual = ToBoolean(text, context) }, null, Machine, Peripheral, Software),
        [TableColumn.ManualCondition] = new(
            (draft, context) => ConditionName(draft.ManualConditionId, context),
            (draft, text, context) => draft with { ManualConditionId = ConditionId(text, context) }, null, Machine, Peripheral, Software),
        [TableColumn.Accessories] = new(
            (draft, context) => Join(draft.Accessories.Select(row =>
                $"{(row.Quantity > 1 ? $"{row.Quantity} x " : null)}{row.Name}{(row.IsPresent ? null : $" ({context.Texts.Absent})")}")),
            (draft, text, context) => draft with { Accessories = [.. Split(text).Select(part => ToAccessory(part, context))] }, null, Machine, Peripheral, Software),
        [TableColumn.Modifications] = new(
            draft => draft.Modifications, (draft, text) => draft with { Modifications = text }, PersonalData.FreeTexts, Machine, Peripheral),
        [TableColumn.Owner] = new(draft => draft.Owner, (draft, text) => draft with { Owner = text }, PersonalData.People),
        [TableColumn.Location] = new(draft => draft.Location, (draft, text) => draft with { Location = text }, PersonalData.ContactsAndPlaces),
        [TableColumn.PurchasePrice] = new(
            draft => draft.PurchasePrice, (draft, text) => draft with { PurchasePrice = ToAmount(text) }, PersonalData.Prices),
        [TableColumn.PurchaseCurrency] = new(
            draft => draft.PurchaseCurrency, (draft, text) => draft with { PurchaseCurrency = text }, PersonalData.Prices),
        [TableColumn.PurchaseDate] = new(
            draft => draft.PurchaseDate, (draft, text) => draft with { PurchaseDate = ToDate(text) }, PersonalData.Prices),
        [TableColumn.Seller] = new(draft => draft.Seller, (draft, text) => draft with { Seller = text }, PersonalData.People),
        [TableColumn.EstimateDate] = new(
            draft => Latest(draft)?.Date, (draft, text) => WithEstimate(draft, estimate => estimate with { Date = ToDate(text) }), PersonalData.Prices),
        [TableColumn.EstimateLow] = new(
            draft => Latest(draft)?.Low, (draft, text) => WithEstimate(draft, estimate => estimate with { Low = ToAmount(text) }), PersonalData.Prices),
        [TableColumn.EstimateHigh] = new(
            draft => Latest(draft)?.High, (draft, text) => WithEstimate(draft, estimate => estimate with { High = ToAmount(text) }), PersonalData.Prices),
        [TableColumn.EstimateCurrency] = new(
            draft => Latest(draft)?.Currency, (draft, text) => WithEstimate(draft, estimate => estimate with { Currency = text }), PersonalData.Prices),
        [TableColumn.Upkeep] = new(
            draft => Join(draft.Upkeeps.Where(row => row.DoneOn is null).OrderBy(row => row.PlannedOn)
                .Select(row => row.PlannedOn is { } day ? $"{row.Task} ({day:yyyy-MM-dd})" : row.Task)),
            null, PersonalData.FreeTexts, Machine, Peripheral),
        [TableColumn.LentTo] = new(
            draft => draft.Loans.Where(loan => loan.ReturnedOn is null).MaxBy(loan => loan.LentOn)?.Borrower, null, PersonalData.People),
        [TableColumn.SoldOn] = new(
            draft => draft.Sale?.SoldOn, (draft, text) => WithSale(draft, sale => sale with { SoldOn = ToDate(text) })),
        [TableColumn.SalePrice] = new(
            draft => draft.Sale?.Price, (draft, text) => WithSale(draft, sale => sale with { Price = ToAmount(text) }), PersonalData.Prices),
        [TableColumn.SaleFees] = new(
            draft => draft.Sale?.Fees, (draft, text) => WithSale(draft, sale => sale with { Fees = ToAmount(text) }), PersonalData.Prices),
        [TableColumn.SaleCurrency] = new(
            draft => draft.Sale?.Currency, (draft, text) => WithSale(draft, sale => sale with { Currency = text }), PersonalData.Prices),
        [TableColumn.Buyer] = new(
            draft => draft.Sale?.Buyer, (draft, text) => WithSale(draft, sale => sale with { Buyer = text }), PersonalData.People),
        [TableColumn.Notes] = new(draft => draft.Notes, (draft, text) => draft with { Notes = text }, PersonalData.FreeTexts),
        [TableColumn.IsPersonal] = new(
            (draft, context) => draft.IsPersonal ? context.Texts.Yes : null,
            (draft, text, context) => draft with { IsPersonal = ToBoolean(text, context) }, PersonalData.Records),
        [TableColumn.EnteredOn] = new(draft => draft.EnteredOn, (draft, text) => draft with { EnteredOn = ToDate(text) }),
        [TableColumn.UpdatedOn] = new(draft => draft.UpdatedOn, (draft, text) => draft with { UpdatedOn = ToDate(text) }),
    };

    public static IReadOnlyList<TableColumn> For(HardwareKind kind) =>
        [.. Enum.GetValues<TableColumn>().Where(column => Rules[column].Kinds is [] || Rules[column].Kinds.Contains(kind))];

    /// <summary>Colonnes de la vue Liste tant que l'utilisateur n'en a pas choisi d'autres.</summary>
    public static IReadOnlyList<TableColumn> Usual(HardwareKind kind) => kind switch
    {
        HardwareKind.Machine =>
        [
            TableColumn.Name, TableColumn.Manufacturer, TableColumn.Year, TableColumn.Family, TableColumn.Condition,
            TableColumn.Working, TableColumn.Location,
        ],
        HardwareKind.Peripheral =>
        [
            TableColumn.Name, TableColumn.Manufacturer, TableColumn.PeripheralType, TableColumn.Connector, TableColumn.Condition,
            TableColumn.Working, TableColumn.Location,
        ],
        HardwareKind.Work =>
        [
            TableColumn.Name, TableColumn.WorkType, TableColumn.Edition, TableColumn.Authors, TableColumn.Manufacturer, TableColumn.Year,
            TableColumn.WorkFormat, TableColumn.Languages, TableColumn.Condition, TableColumn.IsComplete, TableColumn.Location,
        ],
        _ =>
        [
            TableColumn.Name, TableColumn.Platform, TableColumn.Manufacturer, TableColumn.SoftwareType, TableColumn.SoftwareGenre,
            TableColumn.Medium, TableColumn.MediumCount, TableColumn.Condition, TableColumn.Location,
        ],
    };

    /// <summary>Groupe de données personnelles de la colonne, ou <see langword="null"/>.</summary>
    public static PersonalData? GroupOf(TableColumn column) => Rules[column].Group;

    /// <summary>L'emprunteur ne suffit pas à recréer un prêt : cette colonne est seulement exportée.</summary>
    public static bool CanImport(TableColumn column) => Rules[column].Set is not null;

    /// <returns>Texte, nombre, date, ou <see langword="null"/>.</returns>
    internal static object? Read(TableColumn column, HardwareDraft draft, CellContext context) => Rules[column].Get(draft, context);

    /// <exception cref="FormatException">La valeur n'est pas lisible.</exception>
    internal static HardwareDraft Apply(TableColumn column, HardwareDraft draft, string text, CellContext context) =>
        Rules[column].Set!(draft, text, context);

    /// <summary>Complète ce que le fichier peut omettre : monnaie, pays et date d'estimation.</summary>
    internal static HardwareDraft Complete(HardwareDraft draft)
    {
        var market = Markets.Find(null);
        return draft with
        {
            PurchaseCurrency = draft.PurchasePrice is null ? null : draft.PurchaseCurrency ?? market.Currency,
            Sale = draft.Sale is { } sale
                ? sale with { Currency = sale is { Price: null, Fees: null } ? null : sale.Currency ?? market.Currency }
                : null,
            Estimates = [.. draft.Estimates.Where(estimate => estimate.Low is not null || estimate.High is not null).Select(estimate => estimate with
            {
                Date = estimate.Date == default ? DateOnly.FromDateTime(DateTime.Today) : estimate.Date,
                Currency = estimate.Currency ?? market.Currency,
                Country = market.Country,
            })],
        };
    }

    private static string? ConditionName(Guid? id, CellContext context) =>
        id is { } known ? context.ConditionNames.GetValueOrDefault(known) : null;

    private static Guid ConditionId(string text, CellContext context) =>
        context.ConditionIds.TryGetValue(ReferenceEntry.Normalize(text), out var id) ? id : throw new FormatException();

    private static string YesOrNo(bool value, CellContext context) => value ? context.Texts.Yes : context.Texts.No;

    private static bool ToBoolean(string text, CellContext context) =>
        ReferenceEntry.Normalize(text) == ReferenceEntry.Normalize(context.Texts.Yes)
        || (ReferenceEntry.Normalize(text) == ReferenceEntry.Normalize(context.Texts.No) ? false : throw new FormatException());

    private static T Find<T>(IReadOnlyDictionary<T, string> labels, string text)
    {
        foreach (var (value, label) in labels)
        {
            if (ReferenceEntry.Normalize(label) == ReferenceEntry.Normalize(text))
            {
                return value;
            }
        }

        throw new FormatException();
    }

    private static int ToInteger(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        ? number
        : throw new FormatException();

    /// <summary>Accepte 1234.50, 1234,50 et 1'234.50. Refuse 1,234.50, qui se lit de deux façons selon le pays.</summary>
    private static decimal ToAmount(string text) => Amount().IsMatch(text) && decimal.TryParse(
        GroupMark().Replace(text, string.Empty).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
        ? amount
        : throw new FormatException();

    private static DateOnly ToDate(string text) =>
        DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new FormatException();

    private static SpecDraft ToSpec(string text) => text.IndexOf(':', StringComparison.Ordinal) is > 0 and var mark
        ? new SpecDraft(text[..mark].Trim(), text[(mark + 1)..].Trim())
        : throw new FormatException();

    private static string? ToText(CompatibilityDraft row) => row switch
    {
        { OperatingSystem: { } system, Machine: null } => $"{row.Family} > > {system}".Trim(),
        { OperatingSystem: { } system } => $"{row.Family} > {row.Machine} > {system}".Trim(),
        { Machine: null } => row.Family,
        _ => $"{row.Family} > {row.Machine}".Trim(),
    };

    /// <summary>« Machine > Modèle », et pour un logiciel « Machine > Modèle > Système d'exploitation ».</summary>
    private static CompatibilityDraft ToCompatibility(string text, HardwareKind kind)
    {
        var parts = text.Split('>', kind == Software ? 3 : 2, StringSplitOptions.TrimEntries);
        return new CompatibilityDraft(
            Clean(parts[0]), parts.Length > 1 ? Clean(parts[1]) : null, null, parts.Length > 2 ? Clean(parts[2]) : null);
    }

    private static StorageDraft ToStorage(string text)
    {
        var parts = text.Split('>', 3, StringSplitOptions.TrimEntries);
        return new StorageDraft(Clean(parts[0]), parts.Length > 1 ? Clean(parts[1]) : null, parts.Length > 2 ? Clean(parts[2]) : null);
    }

    private static AccessoryDraft ToAccessory(string text, CellContext context)
    {
        var absent = $"({context.Texts.Absent})";
        var isPresent = !text.EndsWith(absent, StringComparison.CurrentCultureIgnoreCase);
        var name = isPresent ? text : text[..^absent.Length].Trim();
        var counted = Counted().Match(name);
        return counted.Success && int.TryParse(counted.Groups[1].Value, CultureInfo.InvariantCulture, out var quantity)
            ? new AccessoryDraft(counted.Groups[2].Value, quantity, isPresent, null, null)
            : new AccessoryDraft(name, 1, isPresent, null, null);
    }

    private static EstimateDraft? Latest(HardwareDraft draft) => draft.Estimates.MaxBy(estimate => estimate.Date);

    private static HardwareDraft WithEstimate(HardwareDraft draft, Func<EstimateDraft, EstimateDraft> change) => draft with
    {
        Estimates = [change(draft.Estimates.Count > 0 ? draft.Estimates[0] : new EstimateDraft(default, null, null, null, null, null, null))],
    };

    private static HardwareDraft WithSale(HardwareDraft draft, Func<SaleDraft, SaleDraft> change) => draft with
    {
        Sale = change(draft.Sale ?? new SaleDraft(default, null, null, null, null, null, null)),
    };

    private static string? Join(IEnumerable<string?> parts) => Clean(string.Join(Separator, parts));

    private static string[] Split(string text) =>
        text.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string? Clean(string text) => string.IsNullOrWhiteSpace(text) ? null : text;

    [GeneratedRegex(@"^(\d{1,3}) ?[x×] (.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Counted();

    [GeneratedRegex(@"^(\d+|\d{1,3}(['’\s]\d{3})+)([.,]\d{1,4})?$")]
    private static partial Regex Amount();

    [GeneratedRegex(@"['’\s]")]
    private static partial Regex GroupMark();

    private sealed record Rule(
        Func<HardwareDraft, CellContext, object?> Get,
        Func<HardwareDraft, string, CellContext, HardwareDraft>? Set,
        PersonalData? Group = null,
        params HardwareKind[] Kinds)
    {
        public Rule(
            Func<HardwareDraft, object?> get,
            Func<HardwareDraft, string, HardwareDraft>? set,
            PersonalData? group = null,
            params HardwareKind[] kinds)
            : this((draft, _) => get(draft), set is null ? null : (draft, text, _) => set(draft, text), group, kinds)
        {
        }
    }
}
