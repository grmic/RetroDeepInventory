using System.Globalization;
using RetroDeepInventory.Application.Overview;

namespace RetroDeepInventory.Presentation;

/// <summary>Textes du tableau de bord, communs au logiciel et au navigateur.</summary>
public static class OverviewLabels
{
    /// <returns>Une ligne par monnaie, par exemple « 1 200 à 1 800 CHF ».</returns>
    public static IReadOnlyList<string> Amounts(IReadOnlyList<MoneyTotal> totals)
    {
        ArgumentNullException.ThrowIfNull(totals);
        static string Number(decimal value) => value.ToString("#,0.##", CultureInfo.CurrentCulture);
        return [.. totals.Select(total => total.Low == total.High
            ? $"{Number(total.Low)} {total.Currency}"
            : Texts.Format("Overview_Range", Number(total.Low), Number(total.High), total.Currency))];
    }

    public static string LoanDetail(OverviewEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Join(entry.Detail, entry.Date is { } day ? Texts.Format(entry.IsLate ? "Overview_LateSince" : "Overview_BackOn", Day(day)) : null);
    }

    public static string FaultDetail(OverviewEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Join(HardwareLabels.WorkingLabel(entry.Working), entry.Detail, entry.Date is { } day ? Day(day) : null);
    }

    public static string UpkeepDetail(OverviewEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Join(entry.Detail, entry.Date is { } day ? Texts.Format(entry.IsLate ? "Overview_LateSince" : "Overview_PlannedOn", Day(day)) : null);
    }

    private static string Day(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
}
