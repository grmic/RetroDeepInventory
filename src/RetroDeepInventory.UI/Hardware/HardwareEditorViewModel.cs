using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>Fiche ouverte à l'écran. Elle connaît ses valeurs, pas leur enregistrement.</summary>
public sealed partial class HardwareEditorViewModel : ObservableObject
{
    private static readonly string[] UsualKeyboardLayouts = ["AZERTY", "QWERTY", "QWERTZ"];

    private readonly HardwareDraft _original;
    private readonly IReadOnlyList<KnownModel> _models;
    private readonly IReadOnlyList<KnownModel> _machines;
    private string _savedState = string.Empty;
    private bool _isLoading = true;
    private string? _filledModel;

    [ObservableProperty]
    private string? _name;

    [ObservableProperty]
    private string? _manufacturer;

    [ObservableProperty]
    private decimal? _year;

    [ObservableProperty]
    private string? _family;

    [ObservableProperty]
    private string? _category;

    [ObservableProperty]
    private string? _peripheralType;

    [ObservableProperty]
    private string? _softwareType;

    [ObservableProperty]
    private string? _softwareGenre;

    [ObservableProperty]
    private string? _platform;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MediumFormats))]
    private string? _medium;

    [ObservableProperty]
    private decimal? _mediumCount;

    [ObservableProperty]
    private string? _mediumFormat;

    [ObservableProperty]
    private bool _hasSccChip;

    [ObservableProperty]
    private bool _isMegaRom;

    /// <summary>Les cases SCC et MegaROM ne concernent que les cartouches MSX.</summary>
    [ObservableProperty]
    private bool _isMsxCartridge;

    [ObservableProperty]
    private string? _softwareVersion;

    [ObservableProperty]
    private string? _softwareLanguage;

    [ObservableProperty]
    private Choice<bool?>? _isOriginalCopy;

    [ObservableProperty]
    private string? _connector;

    [ObservableProperty]
    private string? _processor;

    [ObservableProperty]
    private string? _memory;

    [ObservableProperty]
    private string? _display;

    [ObservableProperty]
    private string? _sound;

    [ObservableProperty]
    private string? _ports;

    [ObservableProperty]
    private string? _builtInLanguage;

    [ObservableProperty]
    private string? _keyboardLayout;

    [ObservableProperty]
    private string? _graphicsCard;

    [ObservableProperty]
    private string? _operatingSystem;

    [ObservableProperty]
    private string? _battery;

    [ObservableProperty]
    private decimal? _batteryCount;

    [ObservableProperty]
    private bool _hasSupply;

    [ObservableProperty]
    private string? _supplyVoltage;

    [ObservableProperty]
    private string? _supplyConnector;

    [ObservableProperty]
    private string? _supplyReference;

    [ObservableProperty]
    private string? _workType;

    [ObservableProperty]
    private string? _authors;

    [ObservableProperty]
    private string? _edition;

    [ObservableProperty]
    private decimal? _pageCount;

    [ObservableProperty]
    private string? _dimensions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCondition))]
    private Choice<WorkFormat?>? _workFormat;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMissingParts))]
    private Choice<bool?>? _isComplete;

    [ObservableProperty]
    private string? _missingParts;

    /// <summary>Langues absentes des cases à cocher.</summary>
    [ObservableProperty]
    private string? _otherLanguages;

    [ObservableProperty]
    private string? _serialNumber;

    [ObservableProperty]
    private string? _reference;

    [ObservableProperty]
    private DateTime? _enteredOn;

    [ObservableProperty]
    private DateTime? _updatedOn;

    [ObservableProperty]
    private string? _owner;

    [ObservableProperty]
    private Choice<WorkingState>? _working;

    [ObservableProperty]
    private Choice<Rarity>? _rarity;

    [ObservableProperty]
    private bool _isPersonal;

    [ObservableProperty]
    private Choice<Guid?>? _condition;

    [ObservableProperty]
    private bool _hasOriginalBox;

    [ObservableProperty]
    private Choice<Guid?>? _boxCondition;

    [ObservableProperty]
    private bool _hasOriginalManual;

    [ObservableProperty]
    private Choice<Guid?>? _manualCondition;

    [ObservableProperty]
    private string? _modifications;

    [ObservableProperty]
    private string? _location;

    [ObservableProperty]
    private decimal? _purchasePrice;

    [ObservableProperty]
    private string? _purchaseCurrency;

    [ObservableProperty]
    private DateTime? _purchaseDate;

    [ObservableProperty]
    private string? _seller;

    [ObservableProperty]
    private string? _notes;

    [ObservableProperty]
    private bool _isSold;

    [ObservableProperty]
    private DateTime? _soldOn;

    [ObservableProperty]
    private decimal? _salePrice;

    [ObservableProperty]
    private decimal? _saleFees;

    [ObservableProperty]
    private string? _saleCurrency;

    [ObservableProperty]
    private string? _buyer;

    [ObservableProperty]
    private string? _buyerContact;

    [ObservableProperty]
    private string? _saleNote;

    [ObservableProperty]
    private Choice<string> _searchCountry;

    [ObservableProperty]
    private bool _isDirty;

    public HardwareEditorViewModel(
        HardwareDraft draft,
        HardwareSuggestions suggestions,
        IReadOnlyList<KnownModel> models,
        IReadOnlyList<ReferenceItem> conditions,
        IReadOnlyList<KnownModel> machines,
        IReadOnlyList<string> compatiblePeripherals,
        IReadOnlyList<string> compatibleSoftware,
        IReadOnlyList<string> relatedWorks)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(machines);
        _original = draft;
        _models = models;
        _machines = machines;
        CompatiblePeripherals = compatiblePeripherals;
        CompatibleSoftware = compatibleSoftware;
        RelatedWorks = relatedWorks;
        Suggestions = suggestions;
        KeyboardLayouts =
            [.. UsualKeyboardLayouts.Union(suggestions.KeyboardLayouts, StringComparer.CurrentCultureIgnoreCase)];
        GraphicsCards = [.. Texts.List("Hardware_UsualGraphicsCards").Union(suggestions.GraphicsCards, StringComparer.CurrentCultureIgnoreCase)];
        OperatingSystems = [.. Texts.List("Hardware_UsualOperatingSystems").Union(suggestions.OperatingSystems, StringComparer.CurrentCultureIgnoreCase)];
        StorageTypes = [.. Texts.List("Hardware_UsualStorageTypes").Union(suggestions.StorageTypes, StringComparer.CurrentCultureIgnoreCase)];
        StorageInterfaces = [.. Texts.List("Hardware_UsualStorageInterfaces").Union(suggestions.StorageInterfaces, StringComparer.CurrentCultureIgnoreCase)];
        StorageCapacities = [.. Texts.List("Hardware_UsualCapacities").Union(suggestions.StorageCapacities, StringComparer.CurrentCultureIgnoreCase)];
        Batteries = [.. Texts.List("Hardware_UsualBatteries").Union(suggestions.Batteries, StringComparer.CurrentCultureIgnoreCase)];
        SupplyVoltages = [.. Texts.List("Hardware_UsualVoltages").Union(suggestions.SupplyVoltages, StringComparer.CurrentCultureIgnoreCase)];
        SupplyConnectors = [.. Texts.List("Hardware_UsualSupplyConnectors").Union(suggestions.SupplyConnectors, StringComparer.CurrentCultureIgnoreCase)];
        Connectors = [.. Texts.List("Hardware_UsualConnectors").Union(suggestions.Connectors, StringComparer.CurrentCultureIgnoreCase)];
        SoftwareLanguages = [.. Texts.List("Software_UsualLanguages").Union(suggestions.SoftwareLanguages, StringComparer.CurrentCultureIgnoreCase)];
        WorkDimensions = [.. Texts.List("Work_UsualDimensions").Union(suggestions.Dimensions, StringComparer.CurrentCultureIgnoreCase)];
        var languages = WorkLanguages.Split(draft.Languages);
        Languages = [.. Texts.List("Software_UsualLanguages").Union(suggestions.WorkLanguages, StringComparer.CurrentCultureIgnoreCase)
            .Select(name => new LanguageChoice(name) { IsChosen = languages.Contains(name, StringComparer.CurrentCultureIgnoreCase) })];
        UpkeepTasks = [.. Texts.List("Upkeep_UsualTasks").Union(suggestions.UpkeepTasks, StringComparer.CurrentCultureIgnoreCase)];
        ModelNames = NamesOf(models);
        Conditions =
        [
            new Choice<Guid?>(null, Texts.Get("Hardware_NotSpecified")),
            .. conditions.Select(condition => new Choice<Guid?>(condition.Id, condition.Name)),
        ];
        _searchCountry = CountryChoice(suggestions.LastCountry);

        FillModel(draft);
        _filledModel = draft.Name is null ? null : draft.ModelKey;
        KeyboardLayout = draft.KeyboardLayout;
        GraphicsCard = draft.GraphicsCard;
        OperatingSystem = draft.OperatingSystem;
        Battery = draft.Battery;
        BatteryCount = draft.BatteryCount;
        HasSupply = draft.HasSupply;
        SupplyVoltage = draft.SupplyVoltage;
        SupplyConnector = draft.SupplyConnector;
        SupplyReference = draft.SupplyReference;
        Medium = draft.Medium;
        MediumCount = draft.MediumCount;
        MediumFormat = draft.MediumFormat;
        HasSccChip = draft.HasSccChip;
        IsMegaRom = draft.IsMegaRom;
        IsMsxCartridge = MsxCartridge.Is(draft);
        SoftwareVersion = draft.SoftwareVersion;
        SoftwareLanguage = draft.SoftwareLanguage;
        IsOriginalCopy = YesOrNo.First(choice => choice.Value == draft.IsOriginalCopy);
        WorkFormat = WorkFormats.First(choice => choice.Value == draft.WorkFormat);
        IsComplete = YesOrNo.First(choice => choice.Value == draft.IsComplete);
        MissingParts = draft.MissingParts;
        OtherLanguages = WorkLanguages.Join(languages.Except(Languages.Select(choice => choice.Name), StringComparer.CurrentCultureIgnoreCase));
        Reference = draft.Reference;
        SerialNumber = draft.SerialNumber;
        Owner = draft.Owner;
        Working = WorkingStates.First(choice => choice.Value == draft.Working);
        Rarity = Rarities.First(choice => choice.Value == draft.Rarity);
        Condition = ConditionChoice(draft.ConditionId);
        HasOriginalBox = draft.HasOriginalBox;
        BoxCondition = ConditionChoice(draft.BoxConditionId);
        HasOriginalManual = draft.HasOriginalManual;
        ManualCondition = ConditionChoice(draft.ManualConditionId);
        Modifications = draft.Modifications;
        Location = draft.Location;
        PurchasePrice = draft.PurchasePrice;
        PurchaseCurrency = draft.PurchaseCurrency ?? Markets.Find(suggestions.LastCountry).Currency;
        PurchaseDate = draft.PurchaseDate?.ToDateTime(TimeOnly.MinValue);
        Seller = draft.Seller;
        Notes = draft.Notes;
        IsPersonal = draft.IsPersonal;
        EnteredOn = draft.EnteredOn?.ToDateTime(TimeOnly.MinValue);
        UpdatedOn = draft.UpdatedOn?.ToDateTime(TimeOnly.MinValue);
        IsSold = draft.Sale is not null;
        SoldOn = draft.Sale?.SoldOn.ToDateTime(TimeOnly.MinValue);
        SalePrice = draft.Sale?.Price;
        SaleFees = draft.Sale?.Fees;
        SaleCurrency = draft.Sale?.Currency ?? Markets.Find(suggestions.LastCountry).Currency;
        Buyer = draft.Sale?.Buyer;
        BuyerContact = draft.Sale?.Contact;
        SaleNote = draft.Sale?.Note;
        foreach (var fault in draft.Faults)
        {
            Faults.Add(new FaultRow
            {
                Date = fault.Date.ToDateTime(TimeOnly.MinValue),
                Problem = fault.Problem,
                Attempts = fault.Attempts,
                Solution = fault.Solution,
                IsResolved = fault.IsResolved,
            });
        }

        foreach (var upkeep in draft.Upkeeps)
        {
            Upkeeps.Add(new UpkeepRow
            {
                Task = upkeep.Task,
                PlannedOn = upkeep.PlannedOn?.ToDateTime(TimeOnly.MinValue),
                DoneOn = upkeep.DoneOn?.ToDateTime(TimeOnly.MinValue),
                IsDone = upkeep.DoneOn is not null,
                Note = upkeep.Note,
            });
        }

        foreach (var loan in draft.Loans)
        {
            Loans.Add(new LoanRow
            {
                Borrower = loan.Borrower,
                Contact = loan.Contact,
                Purpose = loan.Purpose,
                Place = loan.Place,
                LentOn = loan.LentOn.ToDateTime(TimeOnly.MinValue),
                DueOn = loan.DueOn?.ToDateTime(TimeOnly.MinValue),
                ReturnedOn = loan.ReturnedOn?.ToDateTime(TimeOnly.MinValue),
                ConditionBefore = ConditionChoice(loan.ConditionBeforeId),
                ConditionAfter = ConditionChoice(loan.ConditionAfterId),
                Note = loan.Note,
            });
        }

        foreach (var storage in draft.Storages)
        {
            Storages.Add(new StorageRow { Type = storage.Type, Interface = storage.Interface, Capacity = storage.Capacity });
        }

        foreach (var accessory in draft.Accessories)
        {
            Accessories.Add(new AccessoryRow
            {
                Name = accessory.Name,
                Quantity = accessory.Quantity,
                IsPresent = accessory.IsPresent,
                Condition = ConditionChoice(accessory.ConditionId),
                Note = accessory.Note,
                Function = accessory.Function,
                Characteristics = accessory.Characteristics,
                UsedWith = accessory.UsedWith,
            });
        }

        foreach (var estimate in draft.Estimates)
        {
            Estimates.Add(new EstimateRow
            {
                Date = estimate.Date.ToDateTime(TimeOnly.MinValue),
                Low = estimate.Low,
                High = estimate.High,
                Currency = estimate.Currency,
                Country = CountryChoice(estimate.Country),
                Source = estimate.Source,
                Note = estimate.Note,
                FollowsCountry = true,
            });
        }

        foreach (var attachment in draft.Attachments)
        {
            ListFor(attachment.Kind).Add(new AttachmentRow(attachment));
        }

        PropertyChanged += OnValueChanged;
        foreach (var language in Languages)
        {
            language.PropertyChanged += OnValueChanged;
        }

        Track(Specs);
        Track(Compatibilities);
        Track(Faults);
        Track(Upkeeps);
        Track(Loans);
        Track(Storages);
        Track(Accessories);
        Track(Estimates);
        Track(Photos);
        Track(Documents);
        _isLoading = false;

        // Une copie est déjà remplie, mais rien n'en est enregistré.
        IsDirty = IsNew && draft.Name is not null;
        _savedState = IsDirty ? string.Empty : StateOf(ToDraft());
    }

    public static IReadOnlyList<Choice<WorkingState>> WorkingStates { get; } =
    [
        .. new[] { WorkingState.Unknown, WorkingState.Working, WorkingState.PartlyWorking, WorkingState.NotWorking }
            .Select(state => new Choice<WorkingState>(state, HardwareLabels.WorkingLabel(state))),
    ];

    public static IReadOnlyList<Choice<Rarity>> Rarities { get; } =
        [.. Enum.GetValues<Rarity>().Select(rarity => new Choice<Rarity>(rarity, HardwareLabels.RarityLabel(rarity)))];

    public static IReadOnlyList<Choice<WorkFormat?>> WorkFormats { get; } =
    [
        new(null, Texts.Get("Hardware_NotSpecified")),
        .. Enum.GetValues<WorkFormat>().Select(format => new Choice<WorkFormat?>(format, HardwareLabels.FormatLabel(format))),
    ];

    public static IReadOnlyList<Choice<bool?>> YesOrNo { get; } =
        [new(null, Texts.Get("Hardware_NotSpecified")), new(true, Texts.Get("Table_Yes")), new(false, Texts.Get("Table_No"))];

    public static IReadOnlyList<Choice<string>> Countries { get; } =
    [
        new("CH", Texts.Get("Country_CH")),
        new("DE", Texts.Get("Country_DE")),
        new("AT", Texts.Get("Country_AT")),
        new("BE", Texts.Get("Country_BE")),
        new("CA", Texts.Get("Country_CA")),
        new("ES", Texts.Get("Country_ES")),
        new("FR", Texts.Get("Country_FR")),
        new("GB", Texts.Get("Country_GB")),
        new("IT", Texts.Get("Country_IT")),
        new("US", Texts.Get("Country_US")),
    ];

    public static IReadOnlyList<string> Currencies { get; } =
        [.. Markets.All.Select(market => market.Currency).Distinct()];

    public static decimal MinYear => HardwareValidator.MinYear;

    public static decimal MaxYear => HardwareValidator.MaxYear;

    public static decimal MaxPrice => HardwareValidator.MaxPrice;

    public static decimal MaxPages => HardwareValidator.MaxPages;

    public static decimal MaxQuantity => HardwareValidator.MaxQuantity;

    public static int MaxListName => ReferenceEntry.MaxNameLength;

    public static int MaxShortText => HardwareValidator.MaxShortText;

    public static int MaxLongText => HardwareValidator.MaxLongText;

    public bool IsNew => _original.Id is null;

    public Guid? Id => _original.Id;

    /// <summary>Empreinte de la fiche au moment de son ouverture.</summary>
    public string? Version => _original.Version;

    public bool IsMachine => _original.Kind == HardwareKind.Machine;

    public bool IsPeripheral => _original.Kind == HardwareKind.Peripheral;

    public bool IsSoftware => _original.Kind == HardwareKind.Software;

    public bool IsWork => _original.Kind == HardwareKind.Work;

    /// <summary>Un logiciel ou un ouvrage n'a ni clavier, ni ports, ni famille propre : ses compatibilités la donnent.</summary>
    public bool IsDevice => IsMachine || IsPeripheral;

    /// <summary>Un fichier ne s'use pas.</summary>
    public bool ShowsCondition => !IsWork || WorkFormat?.Value != Domain.Hardware.WorkFormat.Digital;

    public bool ShowsMissingParts => IsWork && IsComplete?.Value == false;

    public bool HasCompatibilities => !IsMachine;

    public string ManufacturerLabel => Texts.Get(IsSoftware || IsWork ? "Software_Publisher" : "Hardware_Manufacturer");

    public string ModelTitle => Texts.Get(IsWork ? "Work_Section" : "Hardware_Model");

    public string NameLabel => Texts.Get(IsWork ? "Work_Name" : "Hardware_Name");

    public string ReferenceLabel => Texts.Get(IsWork ? "Work_Reference" : "Hardware_Reference");

    public string SpecsNote => Texts.Get(IsWork ? "Work_SpecsNote" : "Hardware_SpecsNote");

    public string CompatibilityTitle => Texts.Get(IsWork ? "Work_Machines" : "Hardware_Compatibility");

    public string CompatibilityNote => Texts.Get(IsWork ? "Work_MachinesNote" : "Hardware_CompatibilityNote");

    public string AddCompatibilityLabel => Texts.Get(IsWork ? "Work_AddMachine" : "Hardware_AddCompatibility");

    public string SpecsTitle => Texts.Get(IsWork ? "Work_Specs" : IsSoftware ? "Software_Requirements" : "Hardware_Specs");

    public string SerialLabel => Texts.Get(IsSoftware ? "Software_Serial" : "Hardware_Serial");

    public string AccessoriesTitle => Texts.Get(IsSoftware ? "Software_Contents" : "Hardware_Accessories");

    public HardwareSuggestions Suggestions { get; }

    public IReadOnlyList<string> ModelNames { get; }

    public IReadOnlyList<string> KeyboardLayouts { get; }

    public IReadOnlyList<string> GraphicsCards { get; }

    public IReadOnlyList<string> OperatingSystems { get; }

    public IReadOnlyList<string> StorageTypes { get; }

    public IReadOnlyList<string> StorageInterfaces { get; }

    public IReadOnlyList<string> StorageCapacities { get; }

    public IReadOnlyList<string> Batteries { get; }

    public IReadOnlyList<string> SupplyVoltages { get; }

    public IReadOnlyList<string> SupplyConnectors { get; }

    public IReadOnlyList<string> Connectors { get; }

    public IReadOnlyList<string> SoftwareLanguages { get; }

    public IReadOnlyList<string> WorkDimensions { get; }

    public IReadOnlyList<LanguageChoice> Languages { get; }

    /// <summary>Formats du support choisi, par exemple ceux des disquettes 3 pouces.</summary>
    public IReadOnlyList<string> MediumFormats => MediaCatalog.FormatsOf(Medium, Suggestions.MediumFormats);

    /// <summary>Périphériques de la collection qui fonctionnent avec cette machine.</summary>
    public IReadOnlyList<string> CompatiblePeripherals { get; }

    /// <summary>Logiciels de la collection qui fonctionnent avec cette machine.</summary>
    public IReadOnlyList<string> CompatibleSoftware { get; }

    /// <summary>Ouvrages de la collection qui parlent de cette machine.</summary>
    public IReadOnlyList<string> RelatedWorks { get; }

    public bool HasRelatedWorks => RelatedWorks.Count > 0;

    public bool HasCompatibleSoftware => CompatibleSoftware.Count > 0;

    public bool HasCompatiblePeripherals => CompatiblePeripherals.Count > 0;

    public IReadOnlyList<Choice<Guid?>> Conditions { get; }

    public ObservableCollection<SpecRow> Specs { get; } = [];

    public ObservableCollection<CompatibilityRow> Compatibilities { get; } = [];

    public ObservableCollection<FaultRow> Faults { get; } = [];

    /// <summary>Les pannes n'encombrent pas la fiche d'un appareil qui n'en a jamais eu.</summary>
    public bool ShowsFaults =>
        Faults.Count > 0 || Working?.Value is WorkingState.PartlyWorking or WorkingState.NotWorking;

    public ObservableCollection<UpkeepRow> Upkeeps { get; } = [];

    public IReadOnlyList<string> UpkeepTasks { get; }

    public ObservableCollection<LoanRow> Loans { get; } = [];

    public ObservableCollection<StorageRow> Storages { get; } = [];

    public ObservableCollection<AccessoryRow> Accessories { get; } = [];

    public ObservableCollection<EstimateRow> Estimates { get; } = [];

    public ObservableCollection<AttachmentRow> Photos { get; } = [];

    public ObservableCollection<AttachmentRow> Documents { get; } = [];

    public IReadOnlyList<SearchSite> SearchSites => Markets.Find(SearchCountry.Value).Sites;

    /// <summary>Mots proposés aux sites d'annonces, sans répéter le fabricant.</summary>
    public string SearchWords =>
        Name?.Contains(Manufacturer ?? string.Empty, StringComparison.CurrentCultureIgnoreCase) != false
            ? Name ?? string.Empty
            : $"{Manufacturer} {Name}";

    public HardwareDraft ToDraft()
    {
        var draft = ReadFields();

        // Les cases SCC et MegaROM, cachées pour un autre support, ne comptent plus.
        return MsxCartridge.Is(draft) ? draft : draft with { HasSccChip = false, IsMegaRom = false };
    }

    private HardwareDraft ReadFields() => new()
    {
        Id = _original.Id,
        Version = Version,
        Kind = _original.Kind,
        Name = Clean(Name),
        Manufacturer = Clean(Manufacturer),
        Year = Year is { } year ? decimal.ToInt32(year) : null,
        Family = Clean(Family),
        Category = Clean(Category),
        PeripheralType = Clean(PeripheralType),
        SoftwareType = Clean(SoftwareType),
        SoftwareGenre = Clean(SoftwareGenre),
        Platform = Clean(Platform),
        WorkType = Clean(WorkType),
        Authors = Clean(Authors),
        Edition = Clean(Edition),
        PageCount = PageCount is { } pages ? decimal.ToInt32(pages) : null,
        Dimensions = Clean(Dimensions),
        Connector = Clean(Connector),
        Processor = Clean(Processor),
        Memory = Clean(Memory),
        Display = Clean(Display),
        Sound = Clean(Sound),
        Ports = Clean(Ports),
        BuiltInLanguage = Clean(BuiltInLanguage),
        Specs = [.. Specs.Select(row => new SpecDraft(Clean(row.Name), Clean(row.Value)))],
        Compatibilities = [.. Compatibilities.Select(row => new CompatibilityDraft(
            Clean(row.Family), Clean(row.Machine), Clean(row.Note)))],
        KeyboardLayout = Clean(KeyboardLayout),
        GraphicsCard = Clean(GraphicsCard),
        OperatingSystem = Clean(OperatingSystem),
        Battery = Clean(Battery),
        BatteryCount = BatteryCount is { } batteries ? decimal.ToInt32(batteries) : null,
        HasSupply = HasSupply,
        SupplyVoltage = Clean(SupplyVoltage),
        SupplyConnector = Clean(SupplyConnector),
        SupplyReference = Clean(SupplyReference),
        Medium = Clean(Medium),
        MediumCount = MediumCount is { } count ? decimal.ToInt32(count) : null,
        MediumFormat = Clean(MediumFormat),
        HasSccChip = HasSccChip,
        IsMegaRom = IsMegaRom,
        SoftwareVersion = Clean(SoftwareVersion),
        SoftwareLanguage = Clean(SoftwareLanguage),
        IsOriginalCopy = IsOriginalCopy?.Value,
        Reference = Clean(Reference),
        WorkFormat = WorkFormat?.Value,
        IsComplete = IsComplete?.Value,
        MissingParts = IsComplete?.Value == false ? Clean(MissingParts) : null,
        Languages = WorkLanguages.Join([.. Languages.Where(choice => choice.IsChosen).Select(choice => choice.Name), OtherLanguages]),
        SerialNumber = Clean(SerialNumber),
        Owner = Clean(Owner),
        Working = Working?.Value ?? WorkingState.Unknown,
        Rarity = Rarity?.Value ?? default,
        ConditionId = ShowsCondition ? Condition?.Value : null,
        HasOriginalBox = HasOriginalBox,
        BoxConditionId = HasOriginalBox ? BoxCondition?.Value : null,
        HasOriginalManual = HasOriginalManual,
        ManualConditionId = HasOriginalManual ? ManualCondition?.Value : null,
        Modifications = Clean(Modifications),
        Location = Clean(Location),
        PurchasePrice = PurchasePrice,
        PurchaseCurrency = PurchasePrice is null ? null : Clean(PurchaseCurrency),
        PurchaseDate = ToDate(PurchaseDate),
        Seller = Clean(Seller),
        Notes = Clean(Notes),
        IsPersonal = IsPersonal,
        EnteredOn = ToDate(EnteredOn),
        UpdatedOn = ToDate(UpdatedOn),
        Faults = [.. Faults.Select(row => new FaultDraft(
            DateOnly.FromDateTime(row.Date ?? DateTime.Today), Clean(row.Problem), Clean(row.Attempts), Clean(row.Solution), row.IsResolved))],
        Upkeeps = [.. Upkeeps.Select(row => new UpkeepDraft(
            Clean(row.Task), ToDate(row.PlannedOn), row.IsDone ? ToDate(row.DoneOn ?? DateTime.Today) : null, Clean(row.Note)))],
        Loans = [.. Loans.Select(row => new LoanDraft
        {
            Borrower = Clean(row.Borrower),
            Contact = Clean(row.Contact),
            Purpose = Clean(row.Purpose),
            Place = Clean(row.Place),
            LentOn = DateOnly.FromDateTime(row.LentOn ?? DateTime.Today),
            DueOn = ToDate(row.DueOn),
            ReturnedOn = ToDate(row.ReturnedOn),
            ConditionBeforeId = row.ConditionBefore?.Value,
            ConditionAfterId = row.IsReturned ? row.ConditionAfter?.Value : null,
            Note = Clean(row.Note),
        })],
        Sale = IsSold
            ? new SaleDraft(
                ToDate(SoldOn) ?? DateOnly.FromDateTime(DateTime.Today),
                SalePrice,
                SaleFees,
                SalePrice is null && SaleFees is null ? null : Clean(SaleCurrency),
                Clean(Buyer),
                Clean(BuyerContact),
                Clean(SaleNote))
            : null,
        Storages = [.. Storages.Select(row => new StorageDraft(Clean(row.Type), Clean(row.Interface), Clean(row.Capacity)))],
        Accessories = [.. Accessories.Select(row => new AccessoryDraft(
            Clean(row.Name), decimal.ToInt32(row.Quantity ?? 0), row.IsPresent, row.IsPresent ? row.Condition?.Value : null, Clean(row.Note),
            Clean(row.Function), Clean(row.Characteristics), Clean(row.UsedWith)))],
        Estimates = [.. Estimates.Select(row => new EstimateDraft(
            DateOnly.FromDateTime(row.Date ?? DateTime.Today), row.Low, row.High, Clean(row.Currency), row.Country?.Value, Clean(row.Source), row.Note))],
        Attachments = [.. Photos.Concat(Documents).Select(row => row.ToDraft())],
    };

    public void AddFiles(AttachmentKind kind, IEnumerable<AttachmentRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (var row in rows)
        {
            row.IsMain = kind == AttachmentKind.Photo && Photos.Count == 0;
            ListFor(kind).Add(row);
        }
    }

    // Un modèle connu remplit la fiche technique, pour ne pas la ressaisir ni l'effacer.
    partial void OnNameChanged(string? value) => FillFromKnownModel();

    partial void OnManufacturerChanged(string? value) => FillFromKnownModel();

    partial void OnPlatformChanged(string? value) => FillFromKnownModel();

    partial void OnWorkTypeChanged(string? value) => FillFromKnownModel();

    partial void OnEditionChanged(string? value) => FillFromKnownModel();

    partial void OnSearchCountryChanged(Choice<string> value) => OnPropertyChanged(nameof(SearchSites));

    private void FillFromKnownModel()
    {
        if (_isLoading)
        {
            return;
        }

        var known = KnownModel.Find(
            _models,
            new HardwareDraft
            {
                Kind = _original.Kind, Name = Name, Manufacturer = Manufacturer, Platform = Platform, WorkType = WorkType, Edition = Edition,
            });
        var key = known?.Template.ModelKey;
        if (known is null || key == _filledModel)
        {
            return;
        }

        _filledModel = key;
        _isLoading = true;
        FillModel(known.Template);
        _isLoading = false;
        UpdateDirty();
    }

    private void FillModel(HardwareDraft draft)
    {
        Name = draft.Name;
        Manufacturer = draft.Manufacturer;
        Year = draft.Year;
        Family = draft.Family;
        Category = draft.Category;
        PeripheralType = draft.PeripheralType;
        SoftwareType = draft.SoftwareType;
        SoftwareGenre = draft.SoftwareGenre;
        Platform = draft.Platform;
        WorkType = draft.WorkType;
        Authors = draft.Authors;
        Edition = draft.Edition;
        PageCount = draft.PageCount;
        Dimensions = draft.Dimensions;
        Connector = draft.Connector;
        Processor = draft.Processor;
        Memory = draft.Memory;
        Display = draft.Display;
        Sound = draft.Sound;
        Ports = draft.Ports;
        BuiltInLanguage = draft.BuiltInLanguage;
        Specs.Clear();
        foreach (var spec in draft.Specs)
        {
            Specs.Add(new SpecRow { Name = spec.Name, Value = spec.Value });
        }

        Compatibilities.Clear();
        foreach (var row in draft.Compatibilities)
        {
            Compatibilities.Add(new CompatibilityRow
            {
                Family = row.Family,
                Machine = row.Machine,
                Note = row.Note,
                FindFamily = FamilyOfMachine,
            });
        }
    }

    [RelayCommand]
    private void AddSpec() => Specs.Add(new SpecRow());

    [RelayCommand]
    private void RemoveSpec(SpecRow row) => Specs.Remove(row);

    [RelayCommand]
    private void AddCompatibility() => Compatibilities.Add(new CompatibilityRow { FindFamily = FamilyOfMachine });

    [RelayCommand]
    private void RemoveCompatibility(CompatibilityRow row) => Compatibilities.Remove(row);

    [RelayCommand]
    private void AddFault() => Faults.Insert(0, new FaultRow());

    [RelayCommand]
    private void RemoveFault(FaultRow row) => Faults.Remove(row);

    [RelayCommand]
    private void AddUpkeep() => Upkeeps.Insert(0, new UpkeepRow());

    [RelayCommand]
    private void RemoveUpkeep(UpkeepRow row) => Upkeeps.Remove(row);

    [RelayCommand]
    private void AddLoan() => Loans.Insert(0, new LoanRow { ConditionBefore = Condition, ConditionAfter = Conditions[0] });

    [RelayCommand]
    private void RemoveLoan(LoanRow row) => Loans.Remove(row);

    [RelayCommand]
    private void AddStorage() => Storages.Add(new StorageRow());

    [RelayCommand]
    private void RemoveStorage(StorageRow row) => Storages.Remove(row);

    [RelayCommand]
    private void AddAccessory() => Accessories.Add(new AccessoryRow { Condition = Conditions[0] });

    [RelayCommand]
    private void RemoveAccessory(AccessoryRow row) => Accessories.Remove(row);

    [RelayCommand]
    private void AddEstimate() => Estimates.Insert(0, new EstimateRow
    {
        FollowsCountry = true,
        Country = SearchCountry,
    });

    [RelayCommand]
    private void RemoveEstimate(EstimateRow row) => Estimates.Remove(row);

    [RelayCommand]
    private void RemoveAttachment(AttachmentRow row)
    {
        ListFor(row.Kind).Remove(row);
        if (row.IsMain && Photos.Count > 0)
        {
            Photos[0].IsMain = true;
        }
    }

    [RelayCommand]
    private void MakeMain(AttachmentRow row)
    {
        foreach (var photo in Photos)
        {
            photo.IsMain = photo == row;
        }
    }

    partial void OnIsSoldChanged(bool value) => SoldOn ??= value ? DateTime.Today : null;

    partial void OnWorkingChanged(Choice<WorkingState>? value) => OnPropertyChanged(nameof(ShowsFaults));

    private string? FamilyOfMachine(string? machine)
    {
        if (string.IsNullOrWhiteSpace(machine))
        {
            return null;
        }

        var name = ReferenceEntry.Normalize(machine);
        return _machines.FirstOrDefault(model => ReferenceEntry.Normalize(model.Name) == name)?.Template.Family;
    }

    private static IReadOnlyList<string> NamesOf(IReadOnlyList<KnownModel> models) =>
        [.. models.Select(model => model.Name).Distinct(StringComparer.CurrentCultureIgnoreCase)];

    private ObservableCollection<AttachmentRow> ListFor(AttachmentKind kind) =>
        kind == AttachmentKind.Photo ? Photos : Documents;

    private Choice<Guid?> ConditionChoice(Guid? id) =>
        Conditions.FirstOrDefault(choice => choice.Value == id) ?? Conditions[0];

    private static Choice<string> CountryChoice(string? country) =>
        Countries.First(choice => choice.Value == Markets.Find(country).Country);

    private void Track<T>(ObservableCollection<T> rows)
        where T : INotifyPropertyChanged
    {
        foreach (var row in rows)
        {
            row.PropertyChanged += OnValueChanged;
        }

        rows.CollectionChanged += (_, change) =>
        {
            foreach (var row in change.Action == NotifyCollectionChangedAction.Add ? change.NewItems!.OfType<T>() : [])
            {
                row.PropertyChanged += OnValueChanged;
            }

            UpdateDirty();
        };
    }

    private void OnValueChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is not (nameof(IsDirty) or nameof(IsMsxCartridge) or nameof(AttachmentRow.Thumbnail)))
        {
            UpdateDirty();
        }
    }

    private void UpdateDirty()
    {
        if (!_isLoading)
        {
            var draft = ToDraft();
            IsMsxCartridge = MsxCartridge.Is(draft);
            IsDirty = StateOf(draft) != _savedState;
        }
    }

    private static string StateOf(HardwareDraft draft) => JsonSerializer.Serialize(draft);

    private static DateOnly? ToDate(DateTime? value) => value is { } date ? DateOnly.FromDateTime(date) : null;

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
