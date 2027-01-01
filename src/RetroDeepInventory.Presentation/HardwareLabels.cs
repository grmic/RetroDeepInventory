using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Libellés d'une fiche.</summary>
public static class HardwareLabels
{
    public static string WorkingLabel(WorkingState state) => Texts.Get(state switch
    {
        WorkingState.Working => "Working_Yes",
        WorkingState.PartlyWorking => "Working_Partly",
        WorkingState.NotWorking => "Working_No",
        _ => "Working_Unknown",
    });

    public static string FormatLabel(WorkFormat format) => Texts.Get(format == WorkFormat.Paper ? "Work_Paper" : "Work_Digital");

    public static string RarityLabel(Rarity rarity) => Texts.Get(rarity switch
    {
        Rarity.No => "Rarity_No",
        Rarity.Yes => "Rarity_Yes",
        Rarity.Rare => "Rarity_Rare",
        Rarity.VeryRare => "Rarity_VeryRare",
        Rarity.Unobtainable => "Rarity_Unobtainable",
        _ => "Hardware_NotSpecified",
    });

    public static string CountryLabel(string country) => Texts.Get($"Country_{country}");

    public static string Describe(NewEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Texts.Format(
            entry.List switch
            {
                NewEntryList.Manufacturer => "Hardware_NewManufacturer",
                NewEntryList.Family => "Hardware_NewFamily",
                NewEntryList.Category => "Hardware_NewCategory",
                NewEntryList.SoftwareType => "Hardware_NewSoftwareType",
                NewEntryList.SoftwareGenre => "Hardware_NewSoftwareGenre",
                NewEntryList.Platform => "Hardware_NewPlatform",
                NewEntryList.WorkType => "Hardware_NewWorkType",
                NewEntryList.OperatingSystem => "Hardware_NewOperatingSystem",
                NewEntryList.Medium => "Hardware_NewMedium",
                _ => "Hardware_NewPeripheralType",
            },
            entry.Name);
    }

    public static string Describe(AttachmentProblem problem, string fileName) => Texts.Format(
        problem switch
        {
            AttachmentProblem.UnsupportedType => "File_UnsupportedType",
            AttachmentProblem.ContentMismatch => "File_ContentMismatch",
            AttachmentProblem.Empty => "File_Empty",
            _ => "File_TooLarge",
        },
        fileName);

    public static string Describe(DraftProblem problem) => problem switch
    {
        DraftProblem.NameRequired => Texts.Get("Problem_NameRequired"),
        DraftProblem.InvalidListName => Texts.Get("Problem_InvalidListName"),
        DraftProblem.TextTooLong => Texts.Get("Problem_TextTooLong"),
        DraftProblem.InvalidYear => Texts.Format("Problem_InvalidYear", HardwareValidator.MinYear, HardwareValidator.MaxYear),
        DraftProblem.InvalidPrice => Texts.Get("Problem_InvalidPrice"),
        DraftProblem.InvalidCurrency => Texts.Get("Problem_InvalidCurrency"),
        DraftProblem.InvalidCountry => Texts.Get("Problem_InvalidCountry"),
        DraftProblem.InvalidEstimate => Texts.Get("Problem_InvalidEstimate"),
        DraftProblem.InvalidBatteryCount => Texts.Format("Problem_InvalidBatteryCount", HardwareValidator.MaxQuantity),
        DraftProblem.InvalidMediumCount => Texts.Format("Problem_InvalidMediumCount", HardwareValidator.MaxQuantity),
        DraftProblem.InvalidPageCount => Texts.Format("Problem_InvalidPageCount", HardwareValidator.MaxPages),
        DraftProblem.InvalidAccessory => Texts.Get("Problem_InvalidAccessory"),
        DraftProblem.InvalidStorage => Texts.Get("Problem_InvalidStorage"),
        DraftProblem.InvalidFault => Texts.Get("Problem_InvalidFault"),
        DraftProblem.UpkeepTaskRequired => Texts.Get("Problem_UpkeepTaskRequired"),
        DraftProblem.BorrowerRequired => Texts.Get("Problem_BorrowerRequired"),
        DraftProblem.InvalidLoanDates => Texts.Get("Problem_InvalidLoanDates"),
        DraftProblem.InvalidSale => Texts.Get("Problem_InvalidSale"),
        DraftProblem.InvalidSpec => Texts.Get("Problem_InvalidSpec"),
        DraftProblem.NotAnMsxCartridge => Texts.Get("Problem_NotAnMsxCartridge"),
        DraftProblem.InvalidCompatibility => Texts.Get("Problem_InvalidCompatibility"),
        DraftProblem.TooManyRows => Texts.Format("Problem_TooManyRows", HardwareValidator.MaxRows),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };
}
