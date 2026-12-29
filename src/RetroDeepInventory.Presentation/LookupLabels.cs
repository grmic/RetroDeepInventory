using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Textes des recherches sur Internet et des demandes à l'IA.</summary>
public static class LookupLabels
{
    public static string LabelOf(FactField field, HardwareKind kind) => Texts.Get(field switch
    {
        FactField.Manufacturer => kind == HardwareKind.Software ? "Software_Publisher" : "Hardware_Manufacturer",
        FactField.Year => "Hardware_Year",
        FactField.Family => "Hardware_Family",
        FactField.Category => "Hardware_Category",
        FactField.PeripheralType or FactField.SoftwareType => "Table_Type",
        FactField.SoftwareGenre => "Software_Genre",
        FactField.Connector => "Hardware_Connector",
        FactField.Processor => "Hardware_Processor",
        FactField.Memory => "Hardware_Memory",
        FactField.Display => "Hardware_Display",
        FactField.Sound => "Hardware_Sound",
        FactField.BuiltInLanguage => "Hardware_Language",
        FactField.Ports => "Hardware_Ports",
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    });

    public static string Describe(LookupProblem? problem, bool isAi) => Texts.Get(problem switch
    {
        LookupProblem.TooManyRequests => "Fill_TooManyRequests",
        LookupProblem.UnusableModel => "Ai_UnusableModel",
        LookupProblem.Unreachable => isAi ? "Ai_Unreachable" : "Fill_Unreachable",
        _ => isAi ? "Ai_BadAnswer" : "Fill_BadAnswer",
    });
}
