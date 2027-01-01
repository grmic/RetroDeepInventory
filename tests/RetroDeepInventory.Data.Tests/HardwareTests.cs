using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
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
    public async Task Works_keep_their_issues_apart()
    {
        var first = new HardwareDraft
        {
            Kind = HardwareKind.Work, Name = "Tilt", WorkType = "Magazine", Edition = "N° 42", PageCount = 132, WorkFormat = WorkFormat.Paper,
            IsComplete = true, MissingParts = "effacé", Languages = "Français, Anglais",
        };
        var id = (await Service.SaveAsync(first, true, None)).Id!.Value;
        var other = (await Service.SaveAsync(first with { Edition = "N° 43", PageCount = 90 }, true, None)).Id!.Value;
        var poster = (await Service.SaveAsync(first with { WorkType = "Poster", PageCount = 1 }, true, None)).Id!.Value;

        var loaded = (await Service.GetAsync(id, None))!;
        Assert.Equal((132, "Français, Anglais", true, null), (loaded.PageCount, loaded.Languages, loaded.IsComplete, loaded.MissingParts));
        Assert.Equal(90, (await Service.GetAsync(other, None))!.PageCount);
        Assert.Equal(1, (await Service.GetAsync(poster, None))!.PageCount);

        var state = (await _database.Get<IReferenceListService<Condition>>().ListAsync(None))[0].Id;
        await Service.SaveAsync(loaded with { ConditionId = state }, false, None);
        loaded = (await Service.GetAsync(id, None))!;
        Assert.Equal(state, loaded.ConditionId);
        await Service.SaveAsync(loaded with { WorkFormat = WorkFormat.Digital }, false, None);
        Assert.Null((await Service.GetAsync(id, None))!.ConditionId);
        Assert.Equal(other, Assert.Single(await Service.SearchAsync(HardwareKind.Work, "43", None)).Id);
        Assert.Contains(
            DraftProblem.InvalidPageCount,
            (await Service.SaveAsync(first with { PageCount = 0 }, true, None)).Problems);
    }

    [Fact]
    public async Task Software_is_kept_and_found_from_its_machine()
    {
        var machine = (await Service.SaveAsync(C64, false, None)).Id!.Value;
        var saved = await Service.SaveAsync(
            new HardwareDraft
            {
                Kind = HardwareKind.Software,
                Name = "GEOS",
                Manufacturer = "Berkeley Softworks",
                SoftwareType = "Système d'exploitation",
                Medium = "Disquette 5,25 pouces",
                SoftwareVersion = "2.0",
                SoftwareLanguage = "Anglais",
                HasOriginalBox = true,
                Compatibilities = [new("Commodore", "Commodore 64", null)],
            },
            true,
            None);

        var loaded = await Service.GetAsync(saved.Id!.Value, None);
        Assert.Equal(
            ("Système d’exploitation", "Disquette 5,25 pouces", "2.0", "Anglais"),
            (loaded!.SoftwareType, loaded.Medium, loaded.SoftwareVersion, loaded.SoftwareLanguage));
        Assert.True(loaded.HasOriginalBox);
        Assert.Equal("GEOS", Assert.Single(await Service.FindCompatibleAsync(machine, HardwareKind.Software, None)).Name);
        Assert.Empty(await Service.FindCompatibleAsync(machine, HardwareKind.Peripheral, None));
        Assert.Single(await Service.SearchAsync(HardwareKind.Software, "disquette anglais", None));
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, null, None));
    }

    [Fact]
    public async Task One_name_can_have_several_platforms_and_several_copies()
    {
        var msx = new HardwareDraft { Kind = HardwareKind.Software, Name = "Pac-Man", Manufacturer = "Namco", Platform = "MSX", Medium = "Cartouche", IsMegaRom = true, Year = 1984 };
        var ids = new List<Guid>();
        Assert.Equal(new NewEntry(NewEntryList.Manufacturer, "Namco"), Assert.Single((await Service.SaveAsync(msx, false, None)).ToConfirm));
        foreach (var draft in new[] { msx, msx, msx with { Platform = "Commodore 64", Medium = "Cassette", IsMegaRom = false, Year = 1983 } })
        {
            ids.Add((await Service.SaveAsync(draft, true, None)).Id!.Value);
        }

        Assert.Equal(3, ids.Distinct().Count());
        Assert.Equal(2, (await Service.GetKnownModelsAsync(HardwareKind.Software, None)).Count);
        var commodore = (await Service.GetAsync(ids[2], None))!;
        Assert.NotNull((await Service.SaveAsync(commodore with { Year = 1982 }, false, None)).Id);
        Assert.Equal((1984, true), ((await Service.GetAsync(ids[0], None))!.Year, (await Service.GetAsync(ids[1], None))!.IsMegaRom));

        // Corriger la plate-forme d'un exemplaire ne change pas l'autre.
        var second = (await Service.GetAsync(ids[1], None))!;
        Assert.NotNull((await Service.SaveAsync(second with { Platform = "MSX2" }, false, None)).Id);
        Assert.Equal("MSX", (await Service.GetAsync(ids[0], None))!.Platform);

        var machine = (await Service.SaveAsync(C64, false, None)).Id!.Value;
        Assert.Equal(ids[2], Assert.Single(await Service.FindCompatibleAsync(machine, HardwareKind.Software, None)).Id);
        var unknown = await Service.SaveAsync(msx with { Platform = "Vectrex", Medium = "ROM soudée", IsMegaRom = false }, false, None);
        Assert.Equal([NewEntryList.Platform, NewEntryList.Medium], unknown.ToConfirm.Select(entry => entry.List));
    }

    [Fact]
    public async Task Record_dates_fill_themselves_unless_chosen()
    {
        var today = DateOnly.FromDateTime(_database.Clock.GetLocalNow().DateTime);
        async Task<HardwareDraft> SaveAsync(HardwareDraft draft) =>
            (await Service.GetAsync((await Service.SaveAsync(draft, false, None)).Id!.Value, None))!;
        var saved = await SaveAsync(C64);
        Assert.Equal((today, today), (saved.EnteredOn, saved.UpdatedOn));

        _database.Clock.Shift = TimeSpan.FromDays(3);
        saved = await SaveAsync(saved with { Notes = "Nettoyé", EnteredOn = null });
        Assert.Equal((today, today.AddDays(3)), (saved.EnteredOn, saved.UpdatedOn));

        var (entered, updated) = (new DateOnly(2019, 5, 6), new DateOnly(2020, 7, 8));
        saved = await SaveAsync(saved with { EnteredOn = entered, UpdatedOn = updated });
        Assert.Equal((entered, updated), (saved.EnteredOn, saved.UpdatedOn));
        saved = await SaveAsync(saved with { Notes = "Vendu bientôt" });
        Assert.Equal((entered, today.AddDays(3)), (saved.EnteredOn, saved.UpdatedOn));
    }

    [Fact]
    public async Task Complete_record_survives_saving_and_editing()
    {
        var states = await _database.Get<IReferenceListService<Condition>>().ListAsync(None);
        Assert.Equal("Neuf", states[0].Name);
        var draft = C64 with
        {
            SerialNumber = "WG 12345",
            Reference = "RC-742",
            Owner = "Alix",
            KeyboardLayout = "QWERTZ",
            GraphicsCard = " 3dfx Voodoo 2 ",
            OperatingSystem = " MS-DOS 6.22 ",
            Storages = [new("Disque dur", "IDE", "120 Go"), new("Disque dur", "SCSI", "50 Go")],
            Battery = " CR2032 ",
            BatteryCount = 4,
            HasSupply = true,
            SupplyVoltage = "9 V alternatif (CA)",
            SupplyConnector = "DIN 7 broches",
            SupplyReference = "PSU 251053-01",
            Working = WorkingState.Working,
            Rarity = Rarity.Unobtainable,
            ConditionId = states[3].Id,
            HasOriginalBox = true,
            BoxConditionId = states[4].Id,
            HasOriginalManual = true,
            ManualConditionId = states[3].Id,
            Location = "Étagère 2",
            PurchasePrice = 120.50m,
            PurchaseCurrency = "chf",
            PurchaseDate = new DateOnly(2025, 3, 14),
            Seller = "Marché aux puces",
            Faults = [new FaultDraft(new DateOnly(2026, 2, 3), "Écran noir", "Alimentation mesurée", null, false)],
            Accessories =
            [
                new AccessoryDraft("Alimentation", 1, true, states[2].Id, null),
                new AccessoryDraft("Manuel", 1, false, null, "à trouver"),
                new AccessoryDraft("Câble vidéo", 1, true, null, null, "Image et son", "DIN 8 broches vers péritel, 2 m", "Moniteur 1084"),
            ],
            Estimates = [new EstimateDraft(new DateOnly(2026, 1, 1), 100, 180, "CHF", "CH", "Ricardo", null)],
            Attachments = [NewPhoto(out var photoId)],
        };

        var saved = await Service.SaveAsync(draft, false, None);
        Assert.NotNull(saved.Id);
        var loaded = await Service.GetAsync(saved.Id.Value, None);

        Assert.NotNull(loaded);
        Assert.Equal("Commodore", loaded.Family);
        Assert.Equal("QWERTZ", loaded.KeyboardLayout);
        Assert.Equal(Rarity.Unobtainable, loaded.Rarity);
        Assert.Equal(("3dfx Voodoo 2", "MS-DOS 6.22"), (loaded.GraphicsCard, loaded.OperatingSystem));
        Assert.Equal(draft.Storages, loaded.Storages);
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "voodoo scsi dos", None));
        var known = await Service.GetSuggestionsAsync(None);
        Assert.Equal(["IDE", "SCSI"], known.StorageInterfaces);
        Assert.Equal(["Disque dur"], known.StorageTypes);
        Assert.Equal(("CR2032", 4), (loaded.Battery, loaded.BatteryCount));
        Assert.Equal(
            (true, draft.SupplyVoltage, draft.SupplyConnector, draft.SupplyReference),
            (loaded.HasSupply, loaded.SupplyVoltage, loaded.SupplyConnector, loaded.SupplyReference));
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "251053-01", None));
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "cr2032", None));
        Assert.Equal(["CR2032"], (await Service.GetSuggestionsAsync(None)).Batteries);
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "qwertz peritel 1084", None));
        Assert.Equal("CHF", loaded.PurchaseCurrency);
        Assert.Equal(120.50m, loaded.PurchasePrice);
        Assert.Equal(draft.PurchaseDate, loaded.PurchaseDate);
        Assert.Equal("Étagère 2", loaded.Location);
        Assert.Equal(states[4].Id, loaded.BoxConditionId);
        Assert.Equal("RC-742", loaded.Reference);
        Assert.Equal((true, states[3].Id), (loaded.HasOriginalManual, loaded.ManualConditionId));
        Assert.Equal(draft.Faults, loaded.Faults);
        Assert.Equal(draft.Accessories, loaded.Accessories);
        Assert.Equal(draft.Estimates, loaded.Estimates);
        Assert.Equal(draft.Specs, loaded.Specs);
        Assert.True(Assert.Single(loaded.Attachments).IsMain);
        var path = await Service.FindAttachmentPathAsync(saved.Id.Value, photoId, None);
        Assert.Equal(Png, await File.ReadAllBytesAsync(path!, None));

        // Deux enregistrements de suite ne doublent rien, et retirer la boîte efface son état.
        var edited = loaded with { HasOriginalBox = false, HasOriginalManual = false, Accessories = [], Storages = [loaded.Storages[1]], Attachments = [] };
        Assert.Equal(saved.Id, (await Service.SaveAsync(edited, false, None)).Id);
        Assert.True((await Service.SaveAsync(edited, false, None)).IsOutdated);
        Assert.Equal(saved.Id, (await Service.SaveAsync(edited with { Version = null }, false, None)).Id);
        var again = await Service.GetAsync(saved.Id.Value, None);
        Assert.Null(again!.BoxConditionId);
        Assert.Null(again.ManualConditionId);
        Assert.Equal([draft.Storages[1]], again.Storages);
        Assert.Empty(again.Accessories);
        Assert.Single(again.Faults);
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
    public async Task Peripheral_is_compatible_with_a_family_or_a_model()
    {
        var c64 = (await Service.SaveAsync(C64, false, None)).Id!.Value;
        var vic = (await Service.SaveAsync(C64 with { Name = "VIC-20" }, false, None)).Id!.Value;
        var other = (await Service.SaveAsync(C64 with { Name = "520 ST", Manufacturer = "Atari", Family = "Atari" }, false, None)).Id!.Value;
        CompatibilityDraft[] rows = [new("Commodore", "commodore 64", "port série"), new("Atari", null, null)];
        var drive = new HardwareDraft { Kind = HardwareKind.Peripheral, Name = "Lecteur A", Connector = "DIN 6 broches", Compatibilities = rows };
        var id = (await Service.SaveAsync(drive, false, None)).Id!.Value;
        await Service.SaveAsync(drive with { Name = "Lecteur B", Compatibilities = [new("Commodore", null, null)] }, false, None);

        Assert.Equal("DIN 6 broches", (await Service.GetAsync(id, None))!.Connector);
        Assert.Equal(2, (await Service.SearchAsync(HardwareKind.Peripheral, "din 6", None)).Count);
        Assert.Equal(rows, (await Service.GetAsync(id, None))!.Compatibilities);
        Assert.Equal(["Lecteur A", "Lecteur B"], await CompatibleAsync(c64));
        Assert.Equal(["Lecteur B"], await CompatibleAsync(vic));
        Assert.Equal(["Lecteur A"], await CompatibleAsync(other));
        Assert.Equal("Lecteur A", Assert.Single(await Service.SearchAsync(HardwareKind.Peripheral, "atari", None)).Name);

        // Corriger le nom de la machine garde le lien.
        await Service.SaveAsync((await Service.GetAsync(c64, None))! with { Name = "C64" }, false, None);
        Assert.Equal(["Lecteur A", "Lecteur B"], await CompatibleAsync(c64));

        // Enregistrer deux fois ne double rien, et vider la liste la supprime.
        await Service.SaveAsync((await Service.GetAsync(id, None))!, false, None);
        Assert.Equal(2, (await Service.GetAsync(id, None))!.Compatibilities.Count);
        await Service.SaveAsync((await Service.GetAsync(id, None))! with { Compatibilities = [] }, false, None);
        Assert.Empty(await CompatibleAsync(other));

        async Task<IEnumerable<string>> CompatibleAsync(Guid machine) =>
            (await Service.FindCompatibleAsync(machine, HardwareKind.Peripheral, None)).Select(item => item.Name);
    }

    [Fact]
    public async Task Upkeep_is_listed_until_done_or_sold()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        UpkeepDraft[] upkeeps =
        [
            new("Nettoyer le clavier", null, today.AddDays(-9), "À l'alcool"),
            new("Remplacer les condensateurs", today.AddDays(1), null, null),
            new("Retirer la pile", today, null, null),
        ];
        async Task<HardwareSummary?> FindDueAsync() =>
            (await Service.FindAsync(HardwareKind.Machine, new HardwareFilter { UpkeepDueOn = today }, None)).SingleOrDefault();

        var id = (await Service.SaveAsync(C64 with { Upkeeps = upkeeps }, false, None)).Id!.Value;
        Assert.Equal(upkeeps, (await Service.GetAsync(id, None))!.Upkeeps);
        Assert.Equal("Retirer la pile", (await FindDueAsync())!.DueUpkeep);
        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "condensateurs", None));

        await Service.SaveAsync(
            (await Service.GetAsync(id, None))! with { Sale = new(today, null, null, null, null, null, null) }, false, None);
        Assert.Null(await FindDueAsync());

        upkeeps[2] = upkeeps[2] with { DoneOn = today };
        await Service.SaveAsync((await Service.GetAsync(id, None))! with { Sale = null, Upkeeps = upkeeps }, false, None);
        Assert.Null(await FindDueAsync());
        Assert.Null(Assert.Single(await Service.SearchAsync(HardwareKind.Machine, null, None)).DueUpkeep);

        var refused = await Service.SaveAsync(C64 with { Upkeeps = [new(" ", today, null, null)] }, false, None);
        Assert.Equal([DraftProblem.UpkeepTaskRequired], refused.Problems);
    }

    [Fact]
    public async Task Loans_are_kept_and_the_open_one_is_listed()
    {
        var states = await _database.Get<IReferenceListService<Condition>>().ListAsync(None);
        var open = new LoanDraft
        {
            Borrower = "Musée Bolo",
            Contact = "accueil",
            Purpose = "Exposition micro-informatique",
            Place = "Lausanne",
            LentOn = new DateOnly(2026, 5, 1),
            DueOn = new DateOnly(2026, 9, 1),
            ConditionBeforeId = states[1].Id,
            Note = "Avec sa souris",
        };
        var id = (await Service.SaveAsync(C64 with { Loans = [open] }, false, None)).Id!.Value;
        Assert.Equal([open], (await Service.GetAsync(id, None))!.Loans);
        Assert.Equal("Musée Bolo", Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "exposition bolo", None)).LentTo);

        var closed = open with { ReturnedOn = new DateOnly(2026, 8, 30), ConditionAfterId = states[4].Id };
        await Service.SaveAsync((await Service.GetAsync(id, None))! with { Loans = [closed] }, false, None);

        Assert.Equal([closed], (await Service.GetAsync(id, None))!.Loans);
        Assert.Null(Assert.Single(await Service.SearchAsync(HardwareKind.Machine, null, None)).LentTo);
        Assert.Equal(
            ReferenceListOutcome.InUse,
            await _database.Get<IReferenceListService<Condition>>().DeleteAsync(states[4].Id, None));
        Assert.True(await Service.DeleteAsync(id, None));
    }

    [Fact]
    public async Task A_sale_is_kept_and_can_be_cancelled()
    {
        var sale = new SaleDraft(new DateOnly(2026, 11, 2), 250.50m, 12, "CHF", "Dana", "par Ricardo", null);
        var id = (await Service.SaveAsync(C64 with { Sale = sale }, false, None)).Id!.Value;

        var loaded = await Service.GetAsync(id, None);
        Assert.Equal(sale, loaded!.Sale);
        await Service.SaveAsync(loaded, false, None);
        Assert.True(Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "dana", None)).IsSold);

        await Service.SaveAsync(loaded with { Sale = null }, false, None);
        Assert.False(Assert.Single(await Service.SearchAsync(HardwareKind.Machine, null, None)).IsSold);
        await Service.SaveAsync(loaded, false, None);
        Assert.True(await Service.DeleteAsync(id, None));
    }

    [Fact]
    public async Task New_compatible_families_are_confirmed_once()
    {
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Peripheral,
            Name = "Manette",
            Family = "Oric",
            Compatibilities = [new("ORIC", "Atmos", null), new("Enterprise", null, null)],
        };

        var first = await Service.SaveAsync(draft, false, None);
        Assert.Equal([new(NewEntryList.Family, "Oric"), new(NewEntryList.Family, "Enterprise")], first.ToConfirm);

        var id = (await Service.SaveAsync(draft, true, None)).Id!.Value;
        Assert.Equal(["Oric", "Enterprise"], (await Service.GetAsync(id, None))!.Compatibilities.Select(row => row.Family));
        var family = (await _database.Families.ListAsync(None)).Single(item => item.Name == "Enterprise");
        Assert.Equal(ReferenceListOutcome.InUse, await _database.Families.DeleteAsync(family.Id, None));
    }

    [Fact]
    public async Task Operating_systems_of_machines_and_software_share_one_list()
    {
        var list = _database.Get<IReferenceListService<OperatingSystemName>>();
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Software,
            Name = "Traitement de textes",
            Compatibilities = [new("Commodore", null, null, "geos"), new(null, null, "Version 2", " Topos ")],
        };
        Assert.Equal([new(NewEntryList.OperatingSystem, "Topos")], (await Service.SaveAsync(draft, false, None)).ToConfirm);
        var id = (await Service.SaveAsync(draft, true, None)).Id!.Value;
        var machine = (await Service.SaveAsync(C64 with { OperatingSystem = "TOPOS" }, false, None)).Id!.Value;

        var entry = (await list.ListAsync(None)).Single(item => item.Name == "Topos");
        Assert.Equal(ReferenceListOutcome.InUse, await list.DeleteAsync(entry.Id, None));
        Assert.Equal(ReferenceListOutcome.Success, await list.RenameAsync(entry.Id, "Topos 2", None));

        Assert.Equal(["GEOS", "Topos 2"], (await Service.GetAsync(id, None))!.Compatibilities.Select(row => row.OperatingSystem));
        Assert.Equal("Topos 2", (await Service.GetAsync(machine, None))!.OperatingSystem);
        Assert.Contains("Topos 2", (await Service.GetSuggestionsAsync(None)).OperatingSystems);
        Assert.Single(await Service.SearchAsync(HardwareKind.Software, "topos", None));

        // Un périphérique ne demande pas de système.
        var mouse = new HardwareDraft { Kind = HardwareKind.Peripheral, Name = "Souris", Compatibilities = [new("Commodore", null, null, "Inconnu")] };
        var saved = (await Service.SaveAsync(mouse, false, None)).Id!.Value;
        Assert.Null(Assert.Single((await Service.GetAsync(saved, None))!.Compatibilities).OperatingSystem);
    }

    [Fact]
    public async Task Search_ignores_case_and_accents_and_separates_peripherals()
    {
        await Service.SaveAsync(C64 with { Notes = "Clavier jauni, réparé" }, false, None);
        await Service.SaveAsync(
            new HardwareDraft { Kind = HardwareKind.Peripheral, Name = "1541", Manufacturer = "Commodore", PeripheralType = "Lecteur" },
            true, None);

        Assert.Single(await Service.SearchAsync(HardwareKind.Machine, "64 REPARE", None));
        Assert.Empty(await Service.SearchAsync(HardwareKind.Machine, "64 amiga", None));
        Assert.Equal("Lecteur", Assert.Single(await Service.SearchAsync(HardwareKind.Peripheral, "commodore", None)).Category);
        var suggestions = await Service.GetSuggestionsAsync(None);
        Assert.Equal(["Commodore"], suggestions.UsedManufacturers);
        Assert.Contains("Sinclair", suggestions.Manufacturers);
        Assert.Contains("Lecteur", suggestions.PeripheralTypes);
    }

    [Fact]
    public async Task Models_typed_in_a_compatibility_are_proposed_afterwards()
    {
        await Service.SaveAsync(C64, false, None);
        await Service.SaveAsync(
            new HardwareDraft
            {
                Kind = HardwareKind.Peripheral,
                Name = "Lecteur",
                Compatibilities = [new("Sony", "HB-75", null), new("Commodore", C64.Name!.ToUpperInvariant(), null), new("Atari", null, null)],
            },
            true, None);
        await Service.SaveAsync(new HardwareDraft { Kind = HardwareKind.Software, Name = "Jeu", Compatibilities = [new("Sony", "hb-75", null)] }, true, None);

        var names = (await Service.GetSuggestionsAsync(None)).MachineNames;
        Assert.Equal(2, names.Count);
        Assert.Contains(C64.Name, names);
        Assert.Contains("HB-75", names, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Renaming_a_manufacturer_updates_its_records()
    {
        var id = (await Service.SaveAsync(C64, false, None)).Id!.Value;
        var list = _database.Get<IReferenceListService<Manufacturer>>();
        var commodore = (await list.ListAsync(None)).Single(entry => entry.Name == "Commodore");
        Assert.Equal(ReferenceListOutcome.InUse, await list.DeleteAsync(commodore.Id, None));
        Assert.Equal(ReferenceListOutcome.Success, await list.RenameAsync(commodore.Id, "Commodore Business Machines", None));

        // Le même modèle est retrouvé sous le nouveau nom, sans doublon.
        Assert.Equal("Commodore Business Machines", (await Service.GetAsync(id, None))!.Manufacturer);
        await Service.SaveAsync(C64 with { Manufacturer = "commodore business machines" }, false, None);
        Assert.Single(await Service.GetKnownModelsAsync(HardwareKind.Machine, None));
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
