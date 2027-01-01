using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Web.Editing;

public enum FieldType
{
    Text,
    LongText,
    Whole,
    Amount,
    Date,
    Check,
    Choice,
}

/// <param name="Name">Nom dans le formulaire, sans la liste ni le numéro de ligne.</param>
/// <param name="Label">Libellé affiché.</param>
/// <param name="Type">Forme de la saisie.</param>
/// <param name="Suggestions">Valeurs proposées à la saisie, sans obligation.</param>
/// <param name="Choices">Seules valeurs possibles.</param>
/// <param name="Groups">Autres valeurs proposées, rangées sous un titre.</param>
/// <param name="IsTyped">On écrit d'abord : les suggestions aident à la frappe au lieu de former une liste déroulante.</param>
/// <param name="Default">Valeur d'une nouvelle ligne. Elle ne suffit pas à rendre la ligne remplie.</param>
public sealed record Field(
    string Name, string Label, FieldType Type = FieldType.Text, IReadOnlyList<string>? Suggestions = null,
    IReadOnlyList<KeyValuePair<string, string>>? Choices = null, string? Default = null,
    IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>? Groups = null, bool IsTyped = false);

/// <param name="Title">Titre.</param>
/// <param name="Fields">Champs de la partie, ou d'une ligne si <paramref name="List"/> est donné.</param>
/// <param name="Note">Explication.</param>
/// <param name="List">Nom de la liste répétée.</param>
/// <param name="Add">Libellé des lignes vides à remplir.</param>
internal sealed record Section(string Title, IReadOnlyList<Field> Fields, string? Note = null, string? List = null, string? Add = null)
{
    public int RowCount(FormValues values)
    {
        var count = values.LastRow(List!) + 1;
        while (count > 0 && IsEmpty(values, count - 1))
        {
            count--;
        }

        return count;
    }

    public bool IsEmpty(FormValues values, int row) => Fields
        .Where(field => field.Default is null && field.Type is not (FieldType.Check or FieldType.Choice))
        .All(field => values.Text(FormValues.Key(List!, row, field.Name)) is null);
}

/// <summary>
/// Formulaire d'une fiche dans le navigateur : ses champs, ses valeurs et sa lecture. Il ne demande aucun script,
/// donc chaque liste montre quelques lignes vides, et une ligne laissée vide est ignorée.
/// </summary>
internal static class RecordForm
{
    public const string Remove = "retirer";
    public const string MainPhoto = "photo-principale";
    public const string Attachment = "fichier";
    private static readonly string[] UsualKeyboardLayouts = ["AZERTY", "QWERTY", "QWERTZ"];

    /// <summary>Réponse « Non » d'un choix à trois valeurs, dont la première est vide.</summary>
    private const string No = "non";

    private static IReadOnlyList<KeyValuePair<string, string>> YesOrNo =>
        [new(string.Empty, Texts.Get("Hardware_NotSpecified")), new(FormValues.Checked, Texts.Get("Table_Yes")), new(No, Texts.Get("Table_No"))];

    private static string? TextOf(bool? answer) => answer switch { true => FormValues.Checked, false => No, _ => null };

    private static bool? ToAnswer(string? text) => text switch { FormValues.Checked => true, No => false, _ => null };

    /// <summary>Début du nom de la case d'une langue.</summary>
    private const string Language = "langue-";

    private static string KeyOf(string language) => Language + ReferenceEntry.Normalize(language);

    private const string Proposal = "proposition.";

    /// <summary>Case d'une valeur trouvée. Sa valeur est le texte proposé : la fiche se remplit même si la demande a expiré.</summary>
    public static string ProposalKey(FactField field) => $"{Proposal}{field}";

    public static string NameOf(FactField field) => field switch
    {
        FactField.Manufacturer => "fabricant",
        FactField.Year => "annee",
        FactField.Family => "famille",
        FactField.Category => "categorie",
        FactField.PeripheralType => "type-peripherique",
        FactField.SoftwareType => "type-logiciel",
        FactField.SoftwareGenre => "genre",
        FactField.Connector => "connecteur",
        FactField.Processor => "processeur",
        FactField.Memory => "memoire",
        FactField.Display => "affichage",
        FactField.Sound => "son",
        FactField.BuiltInLanguage => "langage",
        FactField.Ports => "ports",
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>Met les valeurs cochées dans la saisie.</summary>
    public static void AcceptProposals(FormValues values, HardwareKind kind)
    {
        foreach (var field in FactFields.For(kind))
        {
            if (values.Text(ProposalKey(field)) is { } proposed)
            {
                values.Set(NameOf(field), proposed);
            }
        }
    }

    public static string AttachmentKey(Guid id, string name) => $"{Attachment}.{id}.{name}";

    public static IReadOnlyList<Section> Describe(
        HardwareKind kind, HardwareSuggestions known, IReadOnlyList<KnownModel> models, IReadOnlyList<KnownModel> machines,
        IReadOnlyList<ReferenceItem> conditions)
    {
        var (isMachine, isPeripheral, isSoftware) = (kind == HardwareKind.Machine, kind == HardwareKind.Peripheral, kind == HardwareKind.Software);
        var isWork = kind == HardwareKind.Work;
        var isDevice = isMachine || isPeripheral;
        var today = FormValues.Write(DateOnly.FromDateTime(DateTime.Today));
        var market = Markets.Find(known.LastCountry);
        IReadOnlyList<string> currencies = [.. Markets.All.Select(entry => entry.Currency).Distinct()];
        IReadOnlyList<KeyValuePair<string, string>> states =
            [new(string.Empty, Texts.Get("Hardware_NotSpecified")), .. conditions.Select(entry => KeyValuePair.Create(entry.Id.ToString(), entry.Name))];
        static IReadOnlyList<Field> Only(params (bool IsShown, Field Field)[] fields) =>
            [.. fields.Where(entry => entry.IsShown).Select(entry => entry.Field)];
        static Field Of(string name, string label, IReadOnlyList<string>? suggestions = null) => new(name, Texts.Get(label), Suggestions: suggestions);
        static Field Typed(string name, string label, FieldType type, string? byDefault = null) => new(name, Texts.Get(label), type, Default: byDefault);
        Field State(string name, string label) => new(name, Texts.Get(label), FieldType.Choice, Choices: states);
        static IReadOnlyList<string> Join(IEnumerable<string> usual, IEnumerable<string> used) => [.. usual.Union(used, StringComparer.CurrentCultureIgnoreCase)];

        var sections = new List<Section>
        {
            new(Texts.Get(isWork ? "Work_Section" : "Hardware_Model"), Only(
                (true, Of("nom", isWork ? "Work_Name" : "Hardware_Name", NamesOf(models)) with { IsTyped = true }),
                (isSoftware, Of("plate-forme", "Software_PlatformField", known.Platforms)),
                (true, Of("fabricant", isSoftware || isWork ? "Software_Publisher" : "Hardware_Manufacturer", known.Manufacturers)),
                (isDevice, Of("famille", "Hardware_Family", known.Families)),
                (isMachine, Of("categorie", "Hardware_Category", known.Categories)),
                (isPeripheral, Of("type-peripherique", "Hardware_PeripheralType", known.PeripheralTypes)),
                (isPeripheral, Of("connecteur", "Hardware_Connector", Join(Texts.List("Hardware_UsualConnectors"), known.Connectors))),
                (isSoftware, Of("type-logiciel", "Software_Type", known.SoftwareTypes)),
                (isSoftware, Of("genre", "Software_GenreField", known.SoftwareGenres)),
                (isWork, Of("type-ouvrage", "Work_Type", known.WorkTypes)),
                (isWork, Of("edition", "Work_Edition")),
                (isWork, Of("auteurs", "Work_Authors", known.Authors) with { IsTyped = true }),
                (isWork, Typed("pages", "Work_PageCount", FieldType.Whole)),
                (isWork, Of("dimensions", "Work_Dimensions", Join(Texts.List("Work_UsualDimensions"), known.Dimensions))),
                (true, Of("reference", isWork ? "Work_Reference" : "Hardware_Reference")),
                (true, Typed("annee", "Hardware_Year", FieldType.Whole)),
                (isMachine, Of("processeur", "Hardware_Processor", known.Processors)),
                (isMachine, Of("memoire", "Hardware_Memory")),
                (isDevice, Of("affichage", "Hardware_Display")),
                (isDevice, Of("son", "Hardware_Sound")),
                (isMachine, Of("langage", "Hardware_Language", known.Languages)),
                (isDevice, Typed("ports", "Hardware_Ports", FieldType.LongText))),
                Texts.Get(isWork ? "Work_SpecsNote" : "Hardware_SpecsNote")),
            new(Texts.Get(isWork ? "Work_Specs" : isSoftware ? "Software_Requirements" : "Hardware_Specs"),
                [Of("nom", "Hardware_SpecName", known.SpecNames), Typed("valeur", "Hardware_SpecValue", FieldType.LongText)],
                List: "caracteristique", Add: Texts.Get("Hardware_AddSpec")),
        };
        if (!isMachine)
        {
            sections.Add(new(Texts.Get(isWork ? "Work_Machines" : "Hardware_Compatibility"),
                Only(
                    (true, Of("famille", "Hardware_Family", known.Families)),
                    (true, Of("machine", "Hardware_CompatibleMachine", known.MachineNames)),
                    (isSoftware, Of("systeme", "Hardware_OperatingSystem", known.OperatingSystems)),
                    (true, Typed("remarque", "Hardware_Note", FieldType.LongText))),
                Texts.Get(isWork ? "Work_MachinesNote" : isSoftware ? "Software_CompatibilityNote" : "Hardware_CompatibilityNote"), "compatible", Texts.Get(isWork ? "Work_AddMachine" : "Hardware_AddCompatibility")));
        }

        sections.AddRange(
        [
            new(Texts.Get("Hardware_Item"), Only(
                (isWork, new Field("format-ouvrage", Texts.Get("Work_Format"), FieldType.Choice, Choices:
                    [
                        new(string.Empty, Texts.Get("Hardware_NotSpecified")),
                        .. Enum.GetValues<WorkFormat>().Select(format => KeyValuePair.Create(format.ToString(), HardwareLabels.FormatLabel(format))),
                    ])),
                (isWork, new Field("complet", Texts.Get("Work_Complete"), FieldType.Choice, Choices: YesOrNo)),
                (isWork, Typed("manque", "Work_MissingPartsWeb", FieldType.LongText)),
                (!isWork, new Field("fonctionnement", Texts.Get("Hardware_Working"), FieldType.Choice, Choices:
                    [.. new[] { WorkingState.Unknown, WorkingState.Working, WorkingState.PartlyWorking, WorkingState.NotWorking }
                        .Select(state => KeyValuePair.Create(state.ToString(), HardwareLabels.WorkingLabel(state)))])),
                (true, State("etat", "Hardware_Condition")),
                (!isWork, Typed("boite", "Hardware_Box", FieldType.Check)),
                (!isWork, State("etat-boite", "Hardware_BoxCondition")),
                (!isWork, Typed("mode-emploi", "Hardware_Manual", FieldType.Check)),
                (!isWork, State("etat-mode-emploi", "Hardware_ManualCondition")),
                (isDevice, Of("clavier", "Hardware_Keyboard", Join(UsualKeyboardLayouts, known.KeyboardLayouts))),
                (isMachine, Of("carte-graphique", "Hardware_GraphicsCard", Join(Texts.List("Hardware_UsualGraphicsCards"), known.GraphicsCards))),
                (isMachine, Of("systeme", "Hardware_OperatingSystem", known.OperatingSystems)),
                (isSoftware, Of("support", "Software_Medium", known.Media)),
                (isSoftware, Typed("nombre-supports", "Software_MediumCount", FieldType.Whole)),
                (isSoftware, Of("format", "Software_MediumFormat", known.MediumFormats) with { Groups = MediaCatalog.FormatsByMedium }),
                (isSoftware, Typed("scc", "Web_SccChip", FieldType.Check)),
                (isSoftware, Typed("megarom", "Web_MegaRom", FieldType.Check)),
                (isSoftware, Of("version", "Software_Version")),
                (isSoftware, Of("langue", "Software_Language", Join(Texts.List("Software_UsualLanguages"), known.SoftwareLanguages))),
                (isSoftware, new Field("copie-originale", Texts.Get("Software_OriginalCopy"), FieldType.Choice, Choices: YesOrNo)),
                (true, new Field("rarete", Texts.Get("Hardware_Rarity"), FieldType.Choice, Choices:
                    [.. Enum.GetValues<Rarity>().Select(rarity => KeyValuePair.Create(rarity.ToString(), HardwareLabels.RarityLabel(rarity)))])),
                (!isWork, Of("serie", isSoftware ? "Software_Serial" : "Hardware_Serial")),
                (true, Of("proprietaire", "Hardware_Owner", known.Owners)),
                (true, Of("emplacement", "Hardware_Location", known.Locations)),
                (isDevice, Typed("modifications", "Hardware_Modifications", FieldType.LongText)),
                (true, Typed("notes", "Hardware_Notes", FieldType.LongText)),
                (true, Typed("fiche-personnelle", "Hardware_PersonalWeb", FieldType.Check)))),
            .. !isWork ? Array.Empty<Section>() :
            [
                new(Texts.Get("Work_Languages"),
                [
                    .. Join(Texts.List("Software_UsualLanguages"), known.WorkLanguages).Select(language => new Field(KeyOf(language), language, FieldType.Check)),
                    Of("autres-langues", "Work_OtherLanguages"),
                ]),
            ],
            .. !isDevice ? Array.Empty<Section>() :
            [
                new(Texts.Get("Hardware_Storage"),
                    [
                        Of("type", "Hardware_StorageType", Join(Texts.List("Hardware_UsualStorageTypes"), known.StorageTypes)),
                        Of("interface", "Hardware_StorageInterface", Join(Texts.List("Hardware_UsualStorageInterfaces"), known.StorageInterfaces)),
                        Of("capacite", "Hardware_StorageCapacity", Join(Texts.List("Hardware_UsualCapacities"), known.StorageCapacities)),
                    ],
                    List: "stockage", Add: Texts.Get("Hardware_AddStorage")),
                new(Texts.Get("Hardware_Power"),
                [
                    Of("pile", "Hardware_Battery", Join(Texts.List("Hardware_UsualBatteries"), known.Batteries)),
                    Typed("nombre-piles", "Hardware_BatteryCount", FieldType.Whole),
                    Typed("alimentation", "Table_HasSupply", FieldType.Check),
                    Of("alimentation-reference", "Hardware_SupplyReference"),
                    Of("alimentation-tension", "Hardware_SupplyVoltage", Join(Texts.List("Hardware_UsualVoltages"), known.SupplyVoltages)),
                    Of("alimentation-connecteur", "Hardware_SupplyConnector", Join(Texts.List("Hardware_UsualSupplyConnectors"), known.SupplyConnectors)),
                ]),
            ],
            .. isWork ? Array.Empty<Section>() :
            [
                new(Texts.Get("Hardware_Faults"),
                    [
                        Typed("date", "Hardware_FaultDate", FieldType.Date, today), Typed("probleme", "Hardware_FaultProblem", FieldType.LongText),
                        Typed("essais", "Hardware_FaultAttempts", FieldType.LongText), Typed("solution", "Hardware_FaultSolution", FieldType.LongText),
                        Typed("reparee", "Hardware_FaultResolved", FieldType.Check),
                    ],
                    List: "panne", Add: Texts.Get("Hardware_AddFault")),
                new(Texts.Get("Upkeep_Title"),
                    [
                        Of("travail", "Upkeep_Task", Join(Texts.List("Upkeep_UsualTasks"), known.UpkeepTasks)), Typed("prevu", "Upkeep_PlannedOn", FieldType.Date),
                        Typed("fait", "Upkeep_DoneOn", FieldType.Date), Typed("remarque", "Hardware_Note", FieldType.LongText),
                    ],
                    List: "entretien", Add: Texts.Get("Upkeep_Add")),
                new(Texts.Get(isSoftware ? "Software_Contents" : "Hardware_Accessories"),
                    [
                        Of("nom", "Hardware_AccessoryName", known.Accessories), Typed("quantite", "Hardware_Quantity", FieldType.Whole, "1"),
                        Typed("present", "Hardware_Present", FieldType.Check, FormValues.Checked), State("etat", "Hardware_Condition"),
                        Of("fonction", "Hardware_Function", known.AccessoryFunctions), Typed("caracteristiques", "Hardware_Characteristics", FieldType.LongText),
                        Of("avec", "Hardware_UsedWith", NamesOf(machines)), Typed("remarque", "Hardware_Note", FieldType.LongText),
                    ],
                    List: "accessoire", Add: Texts.Get("Hardware_AddAccessory")),
            ],
            new(Texts.Get("Hardware_Loans"),
                [
                    Of("a", "Hardware_Borrower", known.Borrowers), Of("pourquoi", "Hardware_LoanPurpose", known.LoanPurposes),
                    Of("lieu", "Hardware_LoanPlace"), Of("contact", "Hardware_LoanContact"),
                    Typed("sorti", "Hardware_LentOn", FieldType.Date, today), Typed("prevu", "Hardware_DueOn", FieldType.Date),
                    Typed("rendu", "Hardware_ReturnedOn", FieldType.Date), State("avant", "Hardware_ConditionBefore"),
                    State("apres", "Hardware_ConditionAfter"), Typed("remarque", "Hardware_LoanNote", FieldType.LongText),
                ],
                Texts.Get("Hardware_LoansNote"), "pret", Texts.Get("Hardware_AddLoan")),
            new(Texts.Get("Hardware_Purchase"),
                [
                    Typed("achat-prix", "Hardware_PurchasePrice", FieldType.Amount), new Field("achat-monnaie", Texts.Get("Hardware_Currency"), Suggestions: currencies, Default: market.Currency),
                    Typed("achat-date", "Hardware_Date", FieldType.Date), Of("vendeur", "Hardware_Seller", known.Sellers),
                ]),
            new(Texts.Get("Hardware_Estimates"),
                [
                    Typed("date", "Hardware_Date", FieldType.Date, today), Typed("minimum", "Hardware_Low", FieldType.Amount), Typed("maximum", "Hardware_High", FieldType.Amount),
                    new Field("monnaie", Texts.Get("Hardware_Currency"), Suggestions: currencies, Default: market.Currency),
                    new Field("pays", Texts.Get("Hardware_Country"), FieldType.Choice, Default: market.Country,
                        Choices: [.. Markets.All.Select(entry => KeyValuePair.Create(entry.Country, HardwareLabels.CountryLabel(entry.Country)))]),
                    Of("source", "Hardware_Source"), Typed("remarque", "Hardware_Note", FieldType.LongText),
                ],
                List: "estimation", Add: Texts.Get("Hardware_AddEstimate")),
            new(Texts.Get("Hardware_Sale"),
                [
                    Typed("vendu", "Hardware_IsSold", FieldType.Check), Typed("vente-date", "Hardware_SoldOn", FieldType.Date),
                    Typed("vente-prix", "Hardware_SalePrice", FieldType.Amount), Typed("vente-frais", "Hardware_SaleFees", FieldType.Amount),
                    new Field("vente-monnaie", Texts.Get("Hardware_Currency"), Suggestions: currencies, Default: market.Currency),
                    Of("acheteur", "Hardware_Buyer"), Of("vente-contact", "Hardware_LoanContact"), Typed("vente-remarque", "Hardware_Note", FieldType.LongText),
                ]),
            new(Texts.Get("Hardware_RecordDates"),
                [Typed("saisie", "Hardware_EnteredOn", FieldType.Date), Typed("mise-a-jour", "Hardware_UpdatedOn", FieldType.Date)]),
        ]);
        return sections;
    }

    public static FormValues ValuesOf(HardwareDraft draft)
    {
        var values = new FormValues();
        values.Set("nom", draft.Name);
        values.Set("fabricant", draft.Manufacturer);
        values.Set("famille", draft.Family);
        values.Set("categorie", draft.Category);
        values.Set("type-peripherique", draft.PeripheralType);
        values.Set("connecteur", draft.Connector);
        values.Set("type-logiciel", draft.SoftwareType);
        values.Set("genre", draft.SoftwareGenre);
        values.Set("plate-forme", draft.Platform);
        values.Set("type-ouvrage", draft.WorkType);
        values.Set("edition", draft.Edition);
        values.Set("auteurs", draft.Authors);
        values.Set("pages", draft.PageCount);
        values.Set("dimensions", draft.Dimensions);
        values.Set("format-ouvrage", draft.WorkFormat?.ToString());
        values.Set("complet", TextOf(draft.IsComplete));
        values.Set("manque", draft.MissingParts);
        foreach (var language in WorkLanguages.Split(draft.Languages))
        {
            values.Set(KeyOf(language), true);
        }

        values.Set("annee", draft.Year);
        values.Set("processeur", draft.Processor);
        values.Set("memoire", draft.Memory);
        values.Set("affichage", draft.Display);
        values.Set("son", draft.Sound);
        values.Set("langage", draft.BuiltInLanguage);
        values.Set("ports", draft.Ports);
        values.Set("fonctionnement", draft.Working.ToString());
        values.Set("rarete", draft.Rarity.ToString());
        values.Set("etat", draft.ConditionId);
        values.Set("boite", draft.HasOriginalBox);
        values.Set("etat-boite", draft.BoxConditionId);
        values.Set("mode-emploi", draft.HasOriginalManual);
        values.Set("etat-mode-emploi", draft.ManualConditionId);
        values.Set("clavier", draft.KeyboardLayout);
        values.Set("carte-graphique", draft.GraphicsCard);
        values.Set("systeme", draft.OperatingSystem);
        values.Set("pile", draft.Battery);
        values.Set("nombre-piles", draft.BatteryCount);
        values.Set("alimentation", draft.HasSupply);
        values.Set("alimentation-reference", draft.SupplyReference);
        values.Set("alimentation-tension", draft.SupplyVoltage);
        values.Set("alimentation-connecteur", draft.SupplyConnector);
        values.Set("support", draft.Medium);
        values.Set("nombre-supports", draft.MediumCount);
        values.Set("format", draft.MediumFormat);
        values.Set("scc", draft.HasSccChip);
        values.Set("megarom", draft.IsMegaRom);
        values.Set("version", draft.SoftwareVersion);
        values.Set("langue", draft.SoftwareLanguage);
        values.Set("copie-originale", TextOf(draft.IsOriginalCopy));
        values.Set("reference", draft.Reference);
        values.Set("serie", draft.SerialNumber);
        values.Set("proprietaire", draft.Owner);
        values.Set("emplacement", draft.Location);
        values.Set("modifications", draft.Modifications);
        values.Set("notes", draft.Notes);
        values.Set("fiche-personnelle", draft.IsPersonal);
        values.Set("saisie", draft.EnteredOn);
        values.Set("mise-a-jour", draft.UpdatedOn);
        values.Set("achat-prix", draft.PurchasePrice);
        values.Set("achat-monnaie", draft.PurchaseCurrency);
        values.Set("achat-date", draft.PurchaseDate);
        values.Set("vendeur", draft.Seller);
        values.Set("vendu", draft.Sale is not null);
        values.Set("vente-date", draft.Sale?.SoldOn);
        values.Set("vente-prix", draft.Sale?.Price);
        values.Set("vente-frais", draft.Sale?.Fees);
        values.Set("vente-monnaie", draft.Sale?.Currency);
        values.Set("acheteur", draft.Sale?.Buyer);
        values.Set("vente-contact", draft.Sale?.Contact);
        values.Set("vente-remarque", draft.Sale?.Note);
        values.SetRows("caracteristique", draft.Specs, row => [("nom", row.Name), ("valeur", row.Value)]);
        values.SetRows("compatible", draft.Compatibilities, row => [("famille", row.Family), ("machine", row.Machine), ("systeme", row.OperatingSystem), ("remarque", row.Note)]);
        values.SetRows("panne", draft.Faults, row =>
            [("date", row.Date), ("probleme", row.Problem), ("essais", row.Attempts), ("solution", row.Solution), ("reparee", row.IsResolved)]);
        values.SetRows("entretien", draft.Upkeeps, row => [("travail", row.Task), ("prevu", row.PlannedOn), ("fait", row.DoneOn), ("remarque", row.Note)]);
        values.SetRows("stockage", draft.Storages, row => [("type", row.Type), ("interface", row.Interface), ("capacite", row.Capacity)]);
        values.SetRows("accessoire", draft.Accessories, row =>
        [
            ("nom", row.Name), ("quantite", row.Quantity), ("present", row.IsPresent), ("etat", row.ConditionId), ("fonction", row.Function),
            ("caracteristiques", row.Characteristics), ("avec", row.UsedWith), ("remarque", row.Note),
        ]);
        values.SetRows("pret", draft.Loans, row =>
        [
            ("a", row.Borrower), ("pourquoi", row.Purpose), ("lieu", row.Place), ("contact", row.Contact), ("sorti", row.LentOn), ("prevu", row.DueOn),
            ("rendu", row.ReturnedOn), ("avant", row.ConditionBeforeId), ("apres", row.ConditionAfterId), ("remarque", row.Note),
        ]);
        values.SetRows("estimation", draft.Estimates, row =>
        [
            ("date", row.Date), ("minimum", row.Low), ("maximum", row.High), ("monnaie", row.Currency), ("pays", row.Country), ("source", row.Source),
            ("remarque", row.Note),
        ]);
        foreach (var file in draft.Attachments)
        {
            values.Set(AttachmentKey(file.Id, "legende"), file.Caption);
            if (file is { Kind: AttachmentKind.Photo, IsMain: true })
            {
                values.Set(MainPhoto, file.Id);
            }
        }

        return values;
    }

    /// <summary>Lit le formulaire. Ce qu'il ne montre pas vient de la fiche d'origine.</summary>
    public static HardwareDraft Read(FormValues values, HardwareDraft original, IReadOnlyList<Section> sections)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        IReadOnlyList<T> Rows<T>(string list, Func<Func<string, string>, T> read)
        {
            var section = sections.FirstOrDefault(entry => entry.List == list);
            return section is null
                ? []
                : [.. Enumerable.Range(0, section.RowCount(values))
                    .Where(row => !section.IsEmpty(values, row) && !values.IsChecked(FormValues.Key(list, row, Remove)))
                    .Select(row => read(name => FormValues.Key(list, row, name)))];
        }

        var (hasBox, hasManual) = (values.IsChecked("boite"), values.IsChecked("mode-emploi"));
        var (price, salePrice, fees) = (values.Amount("achat-prix"), values.Amount("vente-prix"), values.Amount("vente-frais"));
        return original with
        {
            Name = values.Text("nom"),
            Manufacturer = values.Text("fabricant"),
            Family = values.Text("famille"),
            Category = values.Text("categorie"),
            PeripheralType = values.Text("type-peripherique"),
            Connector = values.Text("connecteur"),
            SoftwareType = values.Text("type-logiciel"),
            SoftwareGenre = values.Text("genre"),
            Platform = values.Text("plate-forme"),
            WorkType = values.Text("type-ouvrage"),
            Edition = values.Text("edition"),
            Authors = values.Text("auteurs"),
            PageCount = values.Whole("pages"),
            Dimensions = values.Text("dimensions"),
            WorkFormat = Enum.TryParse<WorkFormat>(values.Text("format-ouvrage"), out var format) && Enum.IsDefined(format) ? format : null,
            IsComplete = ToAnswer(values.Text("complet")),
            MissingParts = values.Text("complet") == No ? values.Text("manque") : null,
            Languages = WorkLanguages.Join(
            [
                .. sections.SelectMany(section => section.Fields)
                    .Where(field => field.Name.StartsWith(Language, StringComparison.Ordinal) && values.IsChecked(field.Name)).Select(field => field.Label),
                values.Text("autres-langues"),
            ]),
            Year = values.Whole("annee"),
            Processor = values.Text("processeur"),
            Memory = values.Text("memoire"),
            Display = values.Text("affichage"),
            Sound = values.Text("son"),
            BuiltInLanguage = values.Text("langage"),
            Ports = values.Text("ports"),
            Specs = Rows("caracteristique", key => new SpecDraft(values.Text(key("nom")), values.Text(key("valeur")))),
            Compatibilities = Rows("compatible", key => new CompatibilityDraft(
                values.Text(key("famille")), values.Text(key("machine")), values.Text(key("remarque")), values.Text(key("systeme")))),
            Working = Enum.TryParse<WorkingState>(values.Text("fonctionnement"), out var working) && Enum.IsDefined(working) ? working : WorkingState.Unknown,
            Rarity = Enum.TryParse<Rarity>(values.Text("rarete"), out var rarity) && Enum.IsDefined(rarity) ? rarity : Rarity.NotSpecified,
            ConditionId = values.Id("etat"),
            HasOriginalBox = hasBox,
            BoxConditionId = hasBox ? values.Id("etat-boite") : null,
            HasOriginalManual = hasManual,
            ManualConditionId = hasManual ? values.Id("etat-mode-emploi") : null,
            KeyboardLayout = values.Text("clavier"),
            GraphicsCard = values.Text("carte-graphique"),
            OperatingSystem = values.Text("systeme"),
            Battery = values.Text("pile"),
            BatteryCount = values.Whole("nombre-piles"),
            HasSupply = values.IsChecked("alimentation"),
            SupplyReference = values.Text("alimentation-reference"),
            SupplyVoltage = values.Text("alimentation-tension"),
            SupplyConnector = values.Text("alimentation-connecteur"),
            Medium = values.Text("support"),
            MediumCount = values.Whole("nombre-supports"),
            MediumFormat = values.Text("format"),
            HasSccChip = values.IsChecked("scc"),
            IsMegaRom = values.IsChecked("megarom"),
            SoftwareVersion = values.Text("version"),
            SoftwareLanguage = values.Text("langue"),
            IsOriginalCopy = ToAnswer(values.Text("copie-originale")),
            Reference = values.Text("reference"),
            SerialNumber = values.Text("serie"),
            Owner = values.Text("proprietaire"),
            Location = values.Text("emplacement"),
            Modifications = values.Text("modifications"),
            Notes = values.Text("notes"),
            IsPersonal = values.IsChecked("fiche-personnelle"),
            EnteredOn = values.Date("saisie"),
            UpdatedOn = values.Date("mise-a-jour"),
            Faults = Rows("panne", key => new FaultDraft(
                values.Date(key("date")) ?? today, values.Text(key("probleme")), values.Text(key("essais")), values.Text(key("solution")), values.IsChecked(key("reparee")))),
            Upkeeps = Rows("entretien", key => new UpkeepDraft(
                values.Text(key("travail")), values.Date(key("prevu")), values.Date(key("fait")), values.Text(key("remarque")))),
            Storages = Rows("stockage", key => new StorageDraft(values.Text(key("type")), values.Text(key("interface")), values.Text(key("capacite")))),
            Accessories = Rows("accessoire", key =>
            {
                var isPresent = values.IsChecked(key("present"));
                return new AccessoryDraft(
                    values.Text(key("nom")), values.Whole(key("quantite")) ?? 0, isPresent, isPresent ? values.Id(key("etat")) : null, values.Text(key("remarque")),
                    values.Text(key("fonction")), values.Text(key("caracteristiques")), values.Text(key("avec")));
            }),
            Loans = Rows("pret", key =>
            {
                var returned = values.Date(key("rendu"));
                return new LoanDraft
                {
                    Borrower = values.Text(key("a")),
                    Purpose = values.Text(key("pourquoi")),
                    Place = values.Text(key("lieu")),
                    Contact = values.Text(key("contact")),
                    LentOn = values.Date(key("sorti")) ?? today,
                    DueOn = values.Date(key("prevu")),
                    ReturnedOn = returned,
                    ConditionBeforeId = values.Id(key("avant")),
                    ConditionAfterId = returned is null ? null : values.Id(key("apres")),
                    Note = values.Text(key("remarque")),
                };
            }),
            PurchasePrice = price,
            PurchaseCurrency = price is null ? null : values.Text("achat-monnaie"),
            PurchaseDate = values.Date("achat-date"),
            Seller = values.Text("vendeur"),
            Estimates = Rows("estimation", key => new EstimateDraft(
                values.Date(key("date")) ?? today, values.Amount(key("minimum")), values.Amount(key("maximum")), values.Text(key("monnaie")),
                values.Text(key("pays")), values.Text(key("source")), values.Text(key("remarque")))),
            Sale = values.IsChecked("vendu")
                ? new SaleDraft(
                    values.Date("vente-date") ?? today, salePrice, fees, salePrice is null && fees is null ? null : values.Text("vente-monnaie"),
                    values.Text("acheteur"), values.Text("vente-contact"), values.Text("vente-remarque"))
                : null,
            Attachments = ReadAttachments(values, original.Attachments),
        };
    }

    /// <summary>
    /// Un modèle déjà connu garde sa fiche technique : seul ce que la personne a écrit la change.
    /// Sans cela, ajouter un second exemplaire avec des champs vides effacerait la fiche du premier.
    /// </summary>
    public static HardwareDraft CompleteFromKnownModel(HardwareDraft draft, HardwareDraft original, IReadOnlyList<KnownModel> models)
    {
        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            return draft;
        }

        var known = KnownModel.Find(models, draft);
        if (known is null || (original.Name is not null && original.ModelKey == known.Template.ModelKey))
        {
            return draft;
        }

        var template = known.Template;
        T? Pick<T>(Func<HardwareDraft, T?> value) =>
            value(draft) is not { } typed || EqualityComparer<T>.Default.Equals(typed, value(original)) ? value(template) : typed;
        IReadOnlyList<T> PickRows<T>(Func<HardwareDraft, IReadOnlyList<T>> rows) =>
            rows(draft).Count == 0 || rows(draft).SequenceEqual(rows(original)) ? rows(template) : rows(draft);
        return draft with
        {
            Manufacturer = known.Manufacturer,
            Year = Pick(entry => entry.Year),
            Family = Pick(entry => entry.Family),
            Category = Pick(entry => entry.Category),
            PeripheralType = Pick(entry => entry.PeripheralType),
            SoftwareType = Pick(entry => entry.SoftwareType),
            SoftwareGenre = Pick(entry => entry.SoftwareGenre),
            Platform = known.Template.Platform,
            Authors = Pick(entry => entry.Authors),
            PageCount = Pick(entry => entry.PageCount),
            Dimensions = Pick(entry => entry.Dimensions),
            Connector = Pick(entry => entry.Connector),
            Processor = Pick(entry => entry.Processor),
            Memory = Pick(entry => entry.Memory),
            Display = Pick(entry => entry.Display),
            Sound = Pick(entry => entry.Sound),
            Ports = Pick(entry => entry.Ports),
            BuiltInLanguage = Pick(entry => entry.BuiltInLanguage),
            Specs = PickRows(entry => entry.Specs),
            Compatibilities = PickRows(entry => entry.Compatibilities),
        };
    }

    private static List<AttachmentDraft> ReadAttachments(FormValues values, IReadOnlyList<AttachmentDraft> before)
    {
        var chosen = values.Id(MainPhoto);
        var kept = before.Where(file => !values.IsChecked(AttachmentKey(file.Id, Remove)))
            .Select(file => file with { Caption = values.Text(AttachmentKey(file.Id, "legende")), IsMain = file.Kind == AttachmentKind.Photo && file.Id == chosen })
            .ToList();
        if (!kept.Exists(file => file.IsMain) && kept.FindIndex(file => file.Kind == AttachmentKind.Photo) is >= 0 and var first)
        {
            kept[first] = kept[first] with { IsMain = true };
        }

        return kept;
    }

    private static IReadOnlyList<string> NamesOf(IReadOnlyList<KnownModel> models) =>
        [.. models.Select(model => model.Name).Distinct(StringComparer.CurrentCultureIgnoreCase)];
}
