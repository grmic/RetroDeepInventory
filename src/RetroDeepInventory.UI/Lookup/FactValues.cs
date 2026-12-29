using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.UI.Hardware;

namespace RetroDeepInventory.UI.Lookup;

/// <summary>Relie chaque champ proposé à sa valeur dans la fiche.</summary>
internal static class FactValues
{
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
