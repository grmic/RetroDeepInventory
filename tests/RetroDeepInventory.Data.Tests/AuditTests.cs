using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class AuditTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();

    private IHardwareService Hardware => _database.Get<IHardwareService>();

    public async ValueTask InitializeAsync() => await _database.Storage.InitializeAsync(None);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_record_leaves_its_changed_fields_but_never_their_values()
    {
        var id = (await Hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "HX-10", Seller = "Nom secret" }, true, None)).Id!.Value;
        var draft = (await Hardware.GetAsync(id, None))!;
        await Hardware.SaveAsync(draft, true, None);
        await Hardware.SaveAsync(draft with { Seller = "Autre secret", PurchasePrice = 12345, PurchaseCurrency = "CHF", Version = null }, true, None);
        await Hardware.DeleteAsync(id, None);

        var entries = Read();
        Assert.Equal([AuditAction.RecordDeleted, AuditAction.RecordChanged, AuditAction.RecordCreated], entries.Select(entry => entry.Action));
        Assert.All(entries, entry => Assert.Equal("HX-10", entry.Target));
        Assert.Equal(["PurchaseCurrency", "PurchasePrice", "Seller"], entries[1].Detail!.Split(',').Order());
        Assert.All(_database.Get<IJournalFiles>().ReadLast(JournalKind.Audit, 99), line =>
        {
            Assert.DoesNotContain("secret", line, StringComparison.Ordinal);
            Assert.DoesNotContain("12345", line, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task A_list_leaves_only_its_successful_changes()
    {
        await _database.Families.AddAsync("Sinclair QL", None);
        await _database.Families.AddAsync("Sinclair QL", None);
        var id = (await _database.Families.ListAsync(None)).Single(item => item.Name == "Sinclair QL").Id;
        await _database.Families.RenameAsync(id, "QL", None);
        await _database.Families.DeleteAsync(id, None);
        Assert.Equal(
            [(AuditAction.EntryDeleted, "QL"), (AuditAction.EntryRenamed, "Sinclair QL → QL"), (AuditAction.EntryAdded, "Sinclair QL")],
            Read().Select(entry => (entry.Action, entry.Target!)));
    }

    [Fact]
    public async Task A_refused_sign_in_never_keeps_what_was_typed()
    {
        var accounts = _database.Get<IAccountService>();
        await accounts.AddAsync("Zem", AccountRole.Administration, "cassette-bleue-42", false, None);
        await accounts.SignInAsync("cassette-bleue-42", "Zem", None);
        await accounts.SignInAsync("zem", "disquette-secrete", None);
        Assert.Equal(
            [(AuditAction.SignInRefused, "Zem"), (AuditAction.SignInRefused, null), (AuditAction.AccountAdded, "Zem")],
            Read().Select(entry => (entry.Action, entry.Target)));
        Assert.All(_database.Get<IJournalFiles>().ReadLast(JournalKind.Audit, 99), line => Assert.DoesNotContain("-", line[60..], StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_backup_is_not_an_export()
    {
        await _database.Get<IAutomaticBackup>().RunAsync(None);
        Assert.Equal(AuditAction.BackedUp, Assert.Single(Read()).Action);
    }

    private IReadOnlyList<AuditEntry> Read() => _database.Get<IAuditLog>().Read(99);
}
