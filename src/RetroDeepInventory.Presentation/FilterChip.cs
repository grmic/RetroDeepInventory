using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Critère compris, que l'utilisateur peut retirer.</summary>
/// <param name="Label">Critère, en toutes lettres.</param>
/// <param name="Without">Recherche sans ce critère.</param>
public sealed record FilterChip(string Label, HardwareFilter Without)
{
    public static IReadOnlyList<FilterChip> For(HardwareKind kind, HardwareFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var chips = new List<FilterChip>();
        void Add(string? label, HardwareFilter without)
        {
            if (label is not null)
            {
                chips.Add(new FilterChip(label, without));
            }
        }

        void AddValue(TableColumn column, string? text, HardwareFilter without) =>
            Add(text is null ? null : Texts.Format("Search_Value", TableLabels.ColumnLabel(column, kind), text), without);
        void AddChoice(bool? choice, string yes, string no, HardwareFilter without) =>
            Add(choice is { } chosen ? Texts.Get(chosen ? yes : no) : null, without);

        var type = kind switch
        {
            HardwareKind.Machine => TableColumn.Category,
            HardwareKind.Peripheral => TableColumn.PeripheralType,
            HardwareKind.Work => TableColumn.WorkType,
            _ => TableColumn.SoftwareType,
        };
        AddValue(kind == HardwareKind.Software ? TableColumn.Platform : TableColumn.Family, filter.Family, filter with { Family = null });
        AddValue(type, filter.Category, filter with { Category = null });
        AddValue(TableColumn.SoftwareGenre, filter.Genre, filter with { Genre = null });
        AddValue(TableColumn.Manufacturer, filter.Manufacturer, filter with { Manufacturer = null });
        AddValue(TableColumn.Medium, filter.Medium, filter with { Medium = null });
        if (filter.YearFrom is { } year && year == filter.YearTo)
        {
            AddValue(TableColumn.Year, $"{year}", filter with { YearFrom = null, YearTo = null });
        }
        else
        {
            Add(filter.YearFrom is { } from ? Texts.Format("Search_From", from) : null, filter with { YearFrom = null });
            Add(filter.YearTo is { } to ? Texts.Format("Search_To", to) : null, filter with { YearTo = null });
        }

        AddValue(
            TableColumn.Working, filter.Working is { } working ? HardwareLabels.WorkingLabel(working) : null, filter with { Working = null });
        AddValue(TableColumn.Condition, filter.Condition, filter with { Condition = null });
        AddChoice(filter.HasOriginalBox, "Search_WithBox", "Search_WithoutBox", filter with { HasOriginalBox = null });
        AddChoice(filter.IsLent, "Search_Lent", "Search_NotLent", filter with { IsLent = null });
        AddChoice(filter.IsSold, "Search_Sold", "Search_NotSold", filter with { IsSold = null });
        AddValue(TableColumn.Location, filter.Location, filter with { Location = null });
        Add(filter.Words is { } words ? Texts.Format("Search_Words", words) : null, filter with { Words = null });
        return chips;
    }
}
