using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Overview;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class OverviewTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);
    private readonly TestDatabase _database = new();

    public async ValueTask InitializeAsync() => await _database.Storage.InitializeAsync(None);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task The_overview_counts_the_collection_and_what_needs_attention()
    {
        var amiga = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Amiga 500",
            PurchasePrice = 100,
            PurchaseCurrency = "CHF",
            Working = WorkingState.PartlyWorking,
            // Seule la dernière estimation compte.
            Estimates = [Estimate(-300, 10, 20, "CHF"), Estimate(-3, 150, 200, "CHF")],
            Faults = [new(Today.AddDays(-9), "Écran noir", null, null, false), new(Today.AddDays(-90), "Souris", null, "Nettoyée", true)],
            Loans = [new LoanDraft { Borrower = "Musée", LentOn = Today.AddDays(-20), DueOn = Today }],
            Upkeeps = [new("Nettoyer", Today.AddDays(31), null, null), new("Pile", null, null, null), new("Poussière", Today.AddDays(-50), Today.AddDays(-40), null)],
        });
        var c64 = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Commodore 64",
            Working = WorkingState.NotWorking,
            PurchasePrice = 50,
            PurchaseCurrency = "EUR",
            Estimates = [Estimate(-1, 80, null, "CHF")],
            Loans = [new LoanDraft { Borrower = "Ana", LentOn = Today.AddDays(-20), DueOn = Today.AddDays(-1) }, new LoanDraft { Borrower = "Rendu", LentOn = Today.AddDays(-60), ReturnedOn = Today.AddDays(-50) }],
            Upkeeps = [new("Condensateurs", Today.AddDays(-1), null, null)],
        });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Software, Name = "GEOS", Working = WorkingState.Working });
        await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Peripheral,
            Name = "1541",
            Working = WorkingState.NotWorking,
            Estimates = [Estimate(-1, 999, 999, "CHF")],
            Sale = new(Today, 60, null, "CHF", null, null, null),
        });

        var overview = await _database.Get<IOverviewReader>().ReadAsync(true, None);
        Assert.Equal((2, 0, 1), (overview.Counts[HardwareKind.Machine], overview.Counts[HardwareKind.Peripheral], overview.Counts[HardwareKind.Software]));
        Assert.Equal((3, 1), (overview.Total, overview.SoldCount));
        Assert.Equal([new MoneyTotal("CHF", 230, 280)], overview.Estimated);
        Assert.Equal([new MoneyTotal("CHF", 100, 100), new MoneyTotal("EUR", 50, 50)], overview.Paid);
        Assert.Equal((2, 2), (overview.EstimatedCount, overview.PaidCount));
        // Un retour prévu aujourd'hui n'est pas encore en retard.
        Assert.Equal([(c64, "Ana", true), (amiga, "Musée", false)], overview.Loans.Select(entry => (entry.ItemId, entry.Detail!, entry.IsLate)));
        Assert.Equal([(amiga, "Écran noir"), (c64, null)], overview.Faults.Select(entry => (entry.ItemId, entry.Detail)));
        Assert.Equal([("Condensateurs", true), ("Pile", false)], overview.Upkeeps.Select(entry => (entry.Detail!, entry.IsLate)));

        var reduced = await _database.Get<IOverviewReader>().ReadAsync(false, None);
        Assert.Equal(3, reduced.Total);
        Assert.Empty(reduced.Estimated);
        Assert.Empty(reduced.Paid);
        Assert.Empty(reduced.Loans);
        Assert.Empty(reduced.Upkeeps);
        Assert.Equal([(amiga, null), (c64, null)], reduced.Faults.Select(entry => (entry.ItemId, entry.Detail)));
    }

    private static EstimateDraft Estimate(int days, decimal low, decimal? high, string currency) =>
        new(Today.AddDays(days), low, high, currency, "CH", null, null);

    private async Task<Guid> AddAsync(HardwareDraft draft) =>
        (await _database.Get<IHardwareService>().SaveAsync(draft, true, None)).Id!.Value;
}
