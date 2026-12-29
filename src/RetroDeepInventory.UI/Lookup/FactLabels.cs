using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Hardware;

namespace RetroDeepInventory.UI.Lookup;

/// <summary>Relie chaque champ proposé à son nom et à sa valeur dans la fiche.</summary>
internal static class FactLabels
{
    public static string LabelOf(FactField field, HardwareKind kind) => Texts.Get(field switch
    {
        FactField.Manufacturer => kind == HardwareKind.Software ? "Software_Publisher" : "Hardware_Manufacturer",
        FactField.Year => "Hardware_Year",
        FactField.Family => kind == HardwareKind.Peripheral ? "Peripheral_Machine" : "Hardware_Family",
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

    public static string? Read(HardwareEditorViewModel editor, FactField field) => field switch
    {
        FactField.Manufacturer => editor.Manufacturer,
        FactField.Year => editor.Year?.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
        FactField.Family => editor.Family,
        FactField.Category => editor.Category,
        FactField.PeripheralType => editor.PeripheralType,
        FactField.SoftwareType => editor.SoftwareType,
        FactField.SoftwareGenre => editor.SoftwareGenre,
        FactField.Connector => editor.Connector,
        FactField.Processor => editor.Processor,
        FactField.Memory => editor.Memory,
        FactField.Display => editor.Display,
        FactField.Sound => editor.Sound,
        FactField.BuiltInLanguage => editor.BuiltInLanguage,
        FactField.Ports => editor.Ports,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    public static void Write(HardwareEditorViewModel editor, FactField field, string value)
    {
        switch (field)
        {
            case FactField.Manufacturer: editor.Manufacturer = value; break;
            case FactField.Year: editor.Year = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            case FactField.Family: editor.Family = value; break;
            case FactField.Category: editor.Category = value; break;
            case FactField.PeripheralType: editor.PeripheralType = value; break;
            case FactField.SoftwareType: editor.SoftwareType = value; break;
            case FactField.SoftwareGenre: editor.SoftwareGenre = value; break;
            case FactField.Connector: editor.Connector = value; break;
            case FactField.Processor: editor.Processor = value; break;
            case FactField.Memory: editor.Memory = value; break;
            case FactField.Display: editor.Display = value; break;
            case FactField.Sound: editor.Sound = value; break;
            case FactField.BuiltInLanguage: editor.BuiltInLanguage = value; break;
            case FactField.Ports: editor.Ports = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }
}
