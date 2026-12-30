using System.Globalization;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Titres des tableaux et de leurs colonnes, dans la langue de l'interface.</summary>
public static class TableLabels
{
    public static TableTexts For(HardwareKind kind) => new()
    {
        Title = TitleOf(kind),
        Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
        Columns = Enum.GetValues<TableColumn>().ToDictionary(column => column, column => ColumnLabel(column, kind)),
        Working = Enum.GetValues<WorkingState>().ToDictionary(state => state, HardwareLabels.WorkingLabel),
        Rarity = Enum.GetValues<Rarity>().ToDictionary(rarity => rarity, HardwareLabels.RarityLabel),
        Yes = Texts.Get("Table_Yes"),
        No = Texts.Get("Table_No"),
        Photo = Texts.Get("Table_Photo"),
        Absent = Texts.Get("Table_Absent"),
    };

    /// <summary>Titres des listes d'une fiche exportée.</summary>
    public static IReadOnlyDictionary<RecordText, string> ForRecord(HardwareKind kind) =>
        Enum.GetValues<RecordText>().ToDictionary(text => text, text => RecordLabel(text, kind));

    private static string RecordLabel(RecordText text, HardwareKind kind) => Texts.Get(text switch
    {
        RecordText.Accessories => kind == HardwareKind.Software ? "Software_Contents" : "Hardware_Accessories",
        RecordText.Faults => "Hardware_Faults",
        RecordText.FaultDate => "Hardware_FaultDate",
        RecordText.FaultProblem => "Hardware_FaultProblem",
        RecordText.FaultAttempts => "Hardware_FaultAttempts",
        RecordText.FaultSolution => "Hardware_FaultSolution",
        RecordText.FaultResolved => "Hardware_FaultResolved",
        RecordText.Upkeeps => "Upkeep_Title",
        RecordText.UpkeepTask => "Upkeep_Task",
        RecordText.PlannedOn => "Upkeep_PlannedOn",
        RecordText.DoneOn => "Upkeep_DoneOn",
        RecordText.AccessoryName => "Hardware_AccessoryName",
        RecordText.Quantity => "Hardware_Quantity",
        RecordText.Present => "Hardware_Present",
        RecordText.Condition => "Hardware_Condition",
        RecordText.Function => "Hardware_Function",
        RecordText.Characteristics => "Hardware_Characteristics",
        RecordText.UsedWith => "Hardware_UsedWith",
        RecordText.Note => "Hardware_Note",
        RecordText.Loans => "Hardware_Loans",
        RecordText.Borrower => "Hardware_Borrower",
        RecordText.Purpose => "Record_Purpose",
        RecordText.Place => "Hardware_LoanPlace",
        RecordText.Contact => "Hardware_LoanContact",
        RecordText.LentOn => "Hardware_LentOn",
        RecordText.DueOn => "Hardware_DueOn",
        RecordText.ReturnedOn => "Hardware_ReturnedOn",
        RecordText.ConditionBefore => "Hardware_ConditionBefore",
        RecordText.ConditionAfter => "Hardware_ConditionAfter",
        RecordText.Estimates => "Hardware_Estimates",
        RecordText.Date => "Hardware_Date",
        RecordText.Low => "Hardware_Low",
        RecordText.High => "Hardware_High",
        RecordText.Currency => "Hardware_Currency",
        RecordText.Country => "Hardware_Country",
        RecordText.Source => "Hardware_Source",
        RecordText.Photos => "Hardware_Photos",
        RecordText.Documents => "Hardware_Documents",
        RecordText.SaleContact => "Record_SaleContact",
        RecordText.SaleNote => "Record_SaleNote",
        _ => throw new ArgumentOutOfRangeException(nameof(text)),
    });

    public static string TitleOf(HardwareKind kind) => Texts.Get(kind switch
    {
        HardwareKind.Machine => "Machines_Title",
        HardwareKind.Peripheral => "Peripherals_Title",
        _ => "Software_Title",
    });

    public static string ColumnLabel(TableColumn column, HardwareKind kind) => Texts.Get(column switch
    {
        TableColumn.Name => "Hardware_Name",
        TableColumn.Manufacturer => kind == HardwareKind.Software ? "Software_Publisher" : "Hardware_Manufacturer",
        TableColumn.Year => "Hardware_Year",
        TableColumn.Family => "Hardware_Family",
        TableColumn.Category => "Hardware_Category",
        TableColumn.PeripheralType or TableColumn.SoftwareType => "Table_Type",
        TableColumn.SoftwareGenre => "Software_Genre",
        TableColumn.Platform => "Software_Platform",
        TableColumn.Connector => "Hardware_Connector",
        TableColumn.Processor => "Hardware_Processor",
        TableColumn.Memory => "Hardware_Memory",
        TableColumn.Display => "Hardware_Display",
        TableColumn.Sound => "Hardware_Sound",
        TableColumn.Ports => "Hardware_Ports",
        TableColumn.BuiltInLanguage => "Hardware_Language",
        TableColumn.Specs => "Table_Specs",
        TableColumn.Compatibilities => "Hardware_Compatibility",
        TableColumn.KeyboardLayout => "Table_Keyboard",
        TableColumn.Battery => "Table_Battery",
        TableColumn.BatteryCount => "Hardware_BatteryCount",
        TableColumn.HasSupply => "Table_HasSupply",
        TableColumn.SupplyVoltage => "Hardware_SupplyVoltage",
        TableColumn.SupplyConnector => "Hardware_SupplyConnector",
        TableColumn.SupplyReference => "Hardware_SupplyReference",
        TableColumn.Medium => "Software_Medium",
        TableColumn.MediumCount => "Software_MediumCount",
        TableColumn.MediumFormat => "Software_MediumFormat",
        TableColumn.HasSccChip => "Software_SccChip",
        TableColumn.IsMegaRom => "Software_MegaRom",
        TableColumn.SoftwareVersion => "Software_Version",
        TableColumn.SoftwareLanguage => "Software_Language",
        TableColumn.Reference => "Hardware_Reference",
        TableColumn.SerialNumber => "Hardware_Serial",
        TableColumn.Working => "Hardware_Working",
        TableColumn.Rarity => "Hardware_Rarity",
        TableColumn.Condition => "Hardware_Condition",
        TableColumn.HasOriginalBox => "Hardware_Box",
        TableColumn.BoxCondition => "Hardware_BoxCondition",
        TableColumn.HasOriginalManual => "Hardware_Manual",
        TableColumn.ManualCondition => "Hardware_ManualCondition",
        TableColumn.Accessories => "Hardware_Accessories",
        TableColumn.Modifications => "Hardware_Modifications",
        TableColumn.Location => "Hardware_Location",
        TableColumn.PurchasePrice => "Hardware_PurchasePrice",
        TableColumn.PurchaseCurrency => "Table_PurchaseCurrency",
        TableColumn.EnteredOn => "Hardware_EnteredOn",
        TableColumn.UpdatedOn => "Hardware_UpdatedOn",
        TableColumn.PurchaseDate => "Table_PurchaseDate",
        TableColumn.Owner => "Hardware_Owner",
        TableColumn.Seller => "Hardware_Seller",
        TableColumn.EstimateDate => "Table_EstimateDate",
        TableColumn.EstimateLow => "Table_EstimateLow",
        TableColumn.EstimateHigh => "Table_EstimateHigh",
        TableColumn.EstimateCurrency => "Table_EstimateCurrency",
        TableColumn.Upkeep => "Upkeep_ToDo",
        TableColumn.LentTo => "Hardware_Borrower",
        TableColumn.SoldOn => "Hardware_SoldOn",
        TableColumn.SalePrice => "Hardware_SalePrice",
        TableColumn.SaleFees => "Table_SaleFees",
        TableColumn.SaleCurrency => "Table_SaleCurrency",
        TableColumn.Buyer => "Hardware_Buyer",
        TableColumn.Notes => "Hardware_Notes",
        _ => throw new ArgumentOutOfRangeException(nameof(column)),
    });
}
