using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class HardwareTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private readonly TestDatabase _database = new();

    private IHardwareService Service => _database.Get<IHardwareService>();

    private static HardwareDraft C64 => new()
    {
        Kind = HardwareKind.Machine,
        Name = "Commodore 64",
        Manufacturer = "Commodore",
        Year = 1982,
        Family = "commodore",
        Category = "Micro-ordinateur",
        Processor = "MOS 6510",
        Specs = [new SpecDraft("Puce sonore", "SID 6581")],
    };

    public async ValueTask InitializeAsync() => await _database.Storage.InitializeAsync(None);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Complete_record_survives_saving_and_editing()
    {
        var states = await _database.Get<IReferenceListService<Condition>>().ListAsync(None);
        Assert.Equal("Neuf", states[0].Name);
        var draft = C64 with
        {
            SerialNumber = "WG 12345",
            Working = WorkingState.Working,
            ConditionId = states[3].Id,
            HasOriginalBox = true,
            BoxConditionId = states[4].Id,
            Location = "Étagère 2",
            PurchasePrice = 120.50m,
            PurchaseCurrency = "chf",
            PurchaseDate = new DateOnly(2025, 3, 14),
            Seller = "Marché aux puces",
            Accessories =
            [
                new AccessoryDraft("Alimentation", 1, true, states[2].Id, null),
                new AccessoryDraft("Manuel", 1, false, null, "à trouver"),
            ],
            Estimates = [new EstimateDraft(new DateOnly(2026, 1, 1), 100, 180, "CHF", "CH", "Ricardo", null)],
            Attachments = [NewPhoto(out var photoId)],
        };

        var saved = await Service.SaveAsync(draft, false, None);
        Assert.NotNull(saved.Id);
        var loaded = await Service.GetAsync(saved.Id.Value, None);

        Assert.NotNull(loaded);
        Assert.Equal("Commodore", loaded.Family);
        Assert.Equal("CHF", loaded.PurchaseCurrency);
        Assert.Equal(120.50m, loaded.PurchasePrice);
        Assert.Equal(draft.PurchaseDate, loaded.PurchaseDate);
        Assert.Equal("Étagère 2", loaded.Location);
        Assert.Equal(states[4].Id, loaded.BoxConditionId);
        Assert.Equal(draft.Accessories, loaded.Accessories);
        Assert.Equal(draft.Estimates, loaded.Estimates);
        Assert.Equal(draft.Specs, loaded.Specs);
        Assert.True(Assert.Single(loaded.Attachments).IsMain);
        var path = await Service.FindAttachmentPathAsync(saved.Id.Value, photoId, None);
        Assert.Equal(Png, await File.ReadAllBytesAsync(path!, None));

        // Deux enregistrements de suite ne doublent rien, et retirer la boîte efface son état.
        var edited = loaded with { HasOriginalBox = false, Accessories = [], Attachments = [] };
        Assert.Equal(saved.Id, (await Service.SaveAsync(edited, false, None)).Id);
        Assert.Equal(saved.Id, (await Service.SaveAsync(edited, false, None)).Id);
        var again = await Service.GetAsync(saved.Id.Value, None);
        Assert.Null(again!.BoxConditionId);
        Assert.Empty(again.Accessories);
        Assert.Single(again.Specs);
        Assert.Single(again.Estimates);
        Assert.False(File.Exists(path));
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, null, None));
    }

    [Fact]
    public async Task Unknown_family_and_category_need_confirmation()
    {
        var draft = C64 with { Name = "Atmos", Manufacturer = "Oric", Family = " Oric ", Category = "Prototype" };

        var first = await Service.SaveAsync(draft, false, None);
        Assert.Null(first.Id);
        Assert.Equal(
            [new NewEntry(NewEntryList.Family, "Oric"), new NewEntry(NewEntryList.Category, "Prototype")], first.ToConfirm);
        Assert.Empty(await Service.SearchAsync(HardwareKind.Machine, null, None));

        Assert.NotNull((await Service.SaveAsync(draft, true, None)).Id);
        Assert.Contains(await _database.Families.ListAsync(None), item => item.Name == "Oric");
    }

    [Fact]
    public async Task Copies_share_their_model_and_renaming_one_does_not_rename_the_others()
    {
        var first = (await Service.SaveAsync(C64, false, None)).Id!.Value;
        var second = (await Service.SaveAsync(C64 with { Name = "COMMODORE 64", SerialNumber = "2" }, false, None)).Id!.Value;
        Assert.Single(await Service.GetKnownModelsAsync(HardwareKind.Machine, None));

        var draft = await Service.GetAsync(second, None);
        await Service.SaveAsync(draft! with { Name = "Commodore 64C" }, false, None);

        Assert.Equal(2, (await Service.GetKnownModelsAsync(HardwareKind.Machine, None)).Count);
        Assert.Equal("Commodore 64", (await Service.GetAsync(first, None))!.Name, ignoreCase: true);

        // Seul exemplaire du modèle : le nom est corrigé, sans laisser l'ancien.
        draft = await Service.GetAsync(second, None);
        await Service.SaveAsync(draft! with { Name = "Commodore 64 C" }, false, None);
        Assert.Equal(2, (await Service.GetKnownModelsAsync(HardwareKind.Machine, None)).Count);
    }

    [Fact]
    public async Task Search_ignores_case_and_accents_and_separates_peripherals()
    {
        await Service.SaveAsync(C64 with { Notes = "Clavier jauni, réparé" }, false, None);
        await Service.SaveAsync(
            new HardwareDraft { Kind = HardwareKind.Peripheral, Name = "1541", Manufacturer = "Commodore", PeripheralType = "Lecteur" },
            false, None);

        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "64 REPARE", None));
        Assert.Empty(await Service.SearchAsync(HardwareKind.Machine, "64 amiga", None));
        Assert.Equal("Lecteur", Assert.Single(await Service.SearchAsync(HardwareKind.Peripheral, "commodore", None)).Category);
        var suggestions = await Service.GetSuggestionsAsync(None);
        Assert.Equal(["Commodore"], suggestions.Manufacturers);
        Assert.Equal(["Lecteur"], suggestions.PeripheralTypes);
    }

    [Fact]
    public async Task Entries_in_use_cannot_be_deleted()
    {
        var states = _database.Get<IReferenceListService<Condition>>();
        var state = (await states.ListAsync(None))[0];
        var id = (await Service.SaveAsync(C64 with { ConditionId = state.Id }, false, None)).Id!.Value;
        var family = (await _database.Families.ListAsync(None)).Single(item => item.Name == "Commodore");

        Assert.Equal(ReferenceListOutcome.InUse, await states.DeleteAsync(state.Id, None));
        Assert.Equal(ReferenceListOutcome.InUse, await _database.Families.DeleteAsync(family.Id, None));

        Assert.True(await Service.DeleteAsync(id, None));
        Assert.Equal(ReferenceListOutcome.Success, await states.DeleteAsync(state.Id, None));
        Assert.False(await Service.DeleteAsync(id, None));
    }

    [Fact]
    public async Task A_refused_file_leaves_nothing_behind()
    {
        var fake = new AttachmentDraft(Guid.NewGuid(), AttachmentKind.Photo, "virus.png", false, null, Source("virus.png", "MZ"u8.ToArray()));

        var result = await Service.SaveAsync(C64 with { Family = "Nouvelle", Attachments = [NewPhoto(out _), fake] }, true, None);

        Assert.Equal(AttachmentProblem.ContentMismatch, result.RejectedFile?.Problem);
        Assert.Empty(Directory.GetFiles(_database.FilesFolder));
        Assert.Empty(await Service.SearchAsync(HardwareKind.Machine, null, None));
        Assert.DoesNotContain(await _database.Families.ListAsync(None), item => item.Name == "Nouvelle");
    }

    [Fact]
    public async Task A_deleted_record_is_not_recreated()
    {
        var result = await Service.SaveAsync(C64 with { Id = Guid.NewGuid() }, false, None);
        Assert.True(result.IsMissing);
    }

    private static AttachmentDraft NewPhoto(out Guid id)
    {
        id = Guid.NewGuid();
        return new AttachmentDraft(id, AttachmentKind.Photo, "face.PNG", false, "Face avant", Source("face.PNG", Png));
    }

    private static AttachmentSource Source(string name, byte[] content) =>
        new(name, () => Task.FromResult<Stream>(new MemoryStream(content)));
}
