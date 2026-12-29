using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Overview;

internal sealed class OverviewReader(IHardwareStore store) : IOverviewReader
{
    private const int DaysAhead = 30;

    public async Task<CollectionOverview> ReadAsync(bool seesPersonalData, CancellationToken cancellationToken)
    {
        var all = new List<HardwareItem>();
        foreach (var kind in Enum.GetValues<HardwareKind>())
        {
            var items = await store.ListAsync(kind, cancellationToken);
            all.AddRange(seesPersonalData ? items : items.Select(PersonalDataEraser.Erase));
        }

        var owned = all.Where(item => item.Sale is null).ToList();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var estimates = owned.Select(item => item.Estimates.MaxBy(estimate => (estimate.Date, estimate.Id))).OfType<Estimate>().ToList();
        var paid = owned.Where(item => item is { PurchasePrice: not null, PurchaseCurrency: not null }).ToList();
        return new CollectionOverview
        {
            Counts = Enum.GetValues<HardwareKind>().ToDictionary(kind => kind, kind => owned.Count(item => item.Model!.Kind == kind)),
            SoldCount = all.Count - owned.Count,
            Estimated = Sum(estimates.Select(estimate => (estimate.Currency, estimate.Low, estimate.High ?? estimate.Low))),
            EstimatedCount = estimates.Count,
            Paid = Sum(paid.Select(item => (item.PurchaseCurrency!, item.PurchasePrice!.Value, item.PurchasePrice.Value))),
            PaidCount = paid.Count,
            Loans = !seesPersonalData ? [] : Order(owned.SelectMany(item => item.Loans
                .Where(loan => loan.ReturnedOn is null)
                .Select(loan => Entry(item, loan.Borrower, loan.DueOn, loan.DueOn < today)))),
            Faults = Order(owned.SelectMany(item => FaultsOf(item))),
            Upkeeps = Order(owned.SelectMany(item => item.Upkeeps
                .Where(upkeep => upkeep.IsDue(today.AddDays(DaysAhead)))
                .Select(upkeep => Entry(item, upkeep.Task, upkeep.PlannedOn, upkeep.PlannedOn < today)))),
        };
    }

    private static List<OverviewEntry> FaultsOf(HardwareItem item)
    {
        var open = item.Faults.Where(fault => !fault.IsResolved).Select(fault => Entry(item, fault.Problem, fault.Date, false)).ToList();
        return open.Count > 0 ? open
            : item.Working is WorkingState.NotWorking or WorkingState.PartlyWorking ? [Entry(item, null, null, false)] : [];
    }

    private static OverviewEntry Entry(HardwareItem item, string? detail, DateOnly? date, bool isLate) =>
        new(item.Id, item.Model!.Kind, item.Model.Name, item.Working, detail, date, isLate);

    private static IReadOnlyList<OverviewEntry> Order(IEnumerable<OverviewEntry> entries) =>
        [.. entries.OrderByDescending(entry => entry.IsLate).ThenBy(entry => entry.Date ?? DateOnly.MaxValue)
            .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)];

    private static IReadOnlyList<MoneyTotal> Sum(IEnumerable<(string Currency, decimal Low, decimal High)> prices) =>
        [.. prices.GroupBy(price => price.Currency, StringComparer.Ordinal)
            .Select(group => new MoneyTotal(group.Key, group.Sum(price => price.Low), group.Sum(price => price.High)))
            .OrderByDescending(total => total.High)];
}
