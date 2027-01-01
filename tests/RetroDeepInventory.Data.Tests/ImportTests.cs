using System.IO.Compression;
using Microsoft.Data.Sqlite;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class ImportTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private readonly TestDatabase _source = new();
    private readonly TestDatabase _target = new();

    private ICollectionImport Import => _target.Get<ICollectionImport>();

    public async ValueTask InitializeAsync()
    {
        await _source.Storage.InitializeAsync(None);
        await _target.Storage.InitializeAsync(None);
        var day = new DateOnly(2026, 3, 4);
        await AddAsync(_source, new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Amiga 500",
            Family = "Commodore",
            Seller = "Camille",
            PurchasePrice = 120.5m,
            PurchaseCurrency = "CHF",
            Location = "Cave",
            Estimates = [new(day, 150, 200, "CHF", "CH", null, null)],
            Loans = [new() { Borrower = "Sacha", LentOn = day }],
            Sale = new(day, 250, null, "CHF", "Dana", null, null),
            Attachments =
            [
                new(Guid.NewGuid(), AttachmentKind.Photo, "face.png", true, null,
                    new AttachmentSource("face.png", () => Task.FromResult<Stream>(new MemoryStream(Png)))),
            ],
        });
        var amiga = Assert.Single(await _source.Get<IHardwareService>().SearchAsync(HardwareKind.Machine, null, None));
        await _source.Get<IChatService>().AskAsync(
            ChatTests.Ask((await _source.Get<IHardwareService>().GetAsync(amiga.Id, None))!, "Quel processeur ?"), _ => { }, None);
        await AddAsync(_source, new HardwareDraft
        {
            Kind = HardwareKind.Peripheral,
            Name = "1084",
            Compatibilities = [new("Commodore", "Amiga 500", null)],
        });
        await AddAsync(_target, new HardwareDraft { Kind = HardwareKind.Machine, Name = "Ancienne machine" });
    }

    public ValueTask DisposeAsync()
    {
        _source.Dispose();
        _target.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(PersonalDataTreatment.Keep)]
    [InlineData(PersonalDataTreatment.Anonymize)]
    [InlineData(PersonalDataTreatment.Exclude)]
    public async Task An_export_replaces_the_collection_after_a_backup(PersonalDataTreatment treatment)
    {
        var archive = await ExportAsync(treatment);
        using (var verified = await Import.VerifyAsync(new MemoryStream(archive), null, None))
        {
            Assert.Equal((1, 1), (verified.Machines, verified.Peripherals));
            Assert.Equal("Ancienne machine", (await MachineAsync()).Name);
            Assert.Equal(0, await Import.ReplaceCollectionAsync(verified, None));
        }

        var machine = await MachineAsync();
        Assert.Equal("Amiga 500", machine.Name);
        Assert.Equal(
            treatment == PersonalDataTreatment.Keep ? ["Quel processeur ?"] : [],
            (await _target.Get<IChatService>().ListAsync(machine.Id, None)).Select(conversation => conversation.Title));
        Assert.True(machine.IsSold);
        var draft = await _target.Get<IHardwareService>().GetAsync(machine.Id, None);
        Assert.Equal(treatment == PersonalDataTreatment.Keep ? "Camille" : null, draft!.Seller is "Personne 1" ? null : draft.Seller);
        if (treatment == PersonalDataTreatment.Keep)
        {
            var path = await _target.Get<IHardwareService>().FindAttachmentPathAsync(machine.Id, draft.Attachments[0].Id, None);
            Assert.Equal(Png, await File.ReadAllBytesAsync(path!, None));
        }

        var backup = Assert.Single(Directory.GetFiles(_target.Folder, "*.sauvegarde.db"));
        Assert.Equal("Ancienne machine", Scalar(backup, "SELECT Name FROM HardwareModels"));

        // La base importée reste modifiable.
        await AddAsync(_target, new HardwareDraft { Kind = HardwareKind.Machine, Name = "Nouvelle", Family = "Commodore" });
    }

    [Theory]
    [InlineData("CREATE TRIGGER piege AFTER INSERT ON Families BEGIN DELETE FROM HardwareItems; END")]
    [InlineData("CREATE VIEW piege AS SELECT * FROM Families")]
    [InlineData("DROP TABLE Sales")]
    [InlineData("ALTER TABLE HardwareItems DROP COLUMN Notes")]
    [InlineData("PRAGMA foreign_keys = OFF; UPDATE HardwareItems SET ModelId = '00000000-0000-0000-0000-000000000009'")]
    [InlineData("UPDATE HardwareItems SET Working = 99")]
    [InlineData("UPDATE HardwareItems SET Rarity = 99")]
    [InlineData("UPDATE HardwareItems SET Working = 'texte'")]
    [InlineData("UPDATE HardwareItems SET PurchaseDate = 'hier'")]
    [InlineData("UPDATE HardwareModels SET Kind = 9")]
    [InlineData("UPDATE HardwareItems SET MediumCount = -1")]
    [InlineData("UPDATE SoftwareMedia SET Name = printf('%.300c', 'x')")]
    [InlineData("UPDATE HardwareModels SET Name = ''")]
    [InlineData("UPDATE HardwareModels SET Year = 3")]
    [InlineData("UPDATE HardwareModels SET NormalizedKey = 'autre' WHERE Kind = 1")]
    [InlineData("UPDATE Families SET Name = printf('%.200c', 'x') WHERE Name = 'Commodore'")]
    [InlineData("UPDATE Attachments SET StoredName = '../../collection.db'")]
    [InlineData("UPDATE Loans SET Borrower = printf('%.300c', 'x')")]
    [InlineData("UPDATE ConversationMessages SET Role = 9")]
    [InlineData("UPDATE ConversationMessages SET Text = ''")]
    [InlineData("UPDATE ConversationMessages SET Source = 'file:///etc/passwd'")]
    [InlineData("UPDATE ConversationMessages SET Source = 'https://exemple.test/' || char(10) || 'file:///etc/passwd'")]
    [InlineData("UPDATE Conversations SET Title = printf('%.300c', 'x')")]
    [InlineData("DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%Initial'")]
    public async Task A_tampered_database_is_refused(string sql)
    {
        var archive = await RewriteAsync(sql);
        Assert.Equal(ImportProblem.UnsafeContent, await ProblemAsync(archive));
    }

    [Fact]
    public async Task A_database_from_a_newer_version_is_named_as_such() => Assert.Equal(
        ImportProblem.NewerVersion,
        await ProblemAsync(await RewriteAsync("INSERT INTO __EFMigrationsHistory VALUES ('29990101000000_Futur', '99.0.0')")));

    [Fact]
    public async Task An_export_from_an_older_version_is_upgraded()
    {
        var archive = await RewriteAsync(WithoutManual + """
            DROP TABLE ConversationMessages;
            DROP TABLE Conversations;
            DROP TABLE Upkeeps;
            ALTER TABLE HardwareItems DROP COLUMN MediumCount;
            ALTER TABLE HardwareItems DROP COLUMN MediumFormat;
            ALTER TABLE HardwareItems DROP COLUMN HasSccChip;
            ALTER TABLE HardwareItems DROP COLUMN IsMegaRom;
            ALTER TABLE HardwareItems DROP COLUMN SoftwareVersion;
            ALTER TABLE HardwareItems DROP COLUMN SoftwareLanguage;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%Software' OR MigrationId LIKE '%MediumFormats' OR MigrationId LIKE '%PeripheralTypes'
                OR MigrationId LIKE '%MsxCartridges' OR MigrationId LIKE '%Conversations' OR MigrationId LIKE '%Upkeeps' OR MigrationId LIKE '%SoftwareGenres'
                OR MigrationId LIKE '%PlatformsAndMedia' OR MigrationId LIKE '%Manufacturers' OR MigrationId LIKE '%Owners' OR MigrationId LIKE '%ManualReferenceDates';
            ALTER TABLE HardwareItems DROP COLUMN Owner;
            ALTER TABLE HardwareModels RENAME COLUMN ManufacturerId TO Manufacturer;
            UPDATE HardwareModels SET
                NormalizedKey = coalesce((SELECT NormalizedName FROM Manufacturers WHERE Id = Manufacturer), '') || char(10) || NormalizedKey,
                Manufacturer = (SELECT Name FROM Manufacturers WHERE Id = Manufacturer);
            ALTER TABLE HardwareModels ADD COLUMN PeripheralType TEXT;
            UPDATE HardwareModels SET PeripheralType = ' écran ' WHERE Kind = 2;
            DELETE FROM PeripheralTypes
            """);
        using var verified = await Import.VerifyAsync(new MemoryStream(archive), null, None);
        Assert.Equal((1, 1, 0), (verified.Machines, verified.Peripherals, verified.Software));

        // Le type saisi dans la fiche rejoint la liste des types.
        await Import.ReplaceCollectionAsync(verified, None);
        Assert.Equal("écran", Assert.Single(await _target.Get<IReferenceListService<PeripheralType>>().ListAsync(None)).Name);
        var peripheral = Assert.Single(await _target.Get<IHardwareService>().SearchAsync(HardwareKind.Peripheral, null, None));
        var upgraded = (await _target.Get<IHardwareService>().GetAsync(peripheral.Id, None))!;
        Assert.Equal("écran", upgraded.PeripheralType);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Now), upgraded.EnteredOn);
        Assert.Null(upgraded.UpdatedOn);
    }

    [Fact]
    public async Task Older_software_receives_its_medium_and_its_only_platform()
    {
        HardwareDraft Program(string name, string medium, params CompatibilityDraft[] rows) =>
            new() { Kind = HardwareKind.Software, Name = name, Medium = medium, Compatibilities = rows };
        await AddAsync(_source, Program("Nemesis 2", "Cartouche", new CompatibilityDraft("MSX", null, null)) with { HasSccChip = true });
        await AddAsync(_source, Program("Pac-Man", "Cassette", new CompatibilityDraft("Commodore", "Commodore 64", null)));
        await AddAsync(_source, Program("Elite", "Cassette", new("Acorn", null, null), new("Commodore", null, null)));
        var archive = await RewriteAsync(WithoutManual + """
            PRAGMA foreign_keys = OFF;
            ALTER TABLE HardwareItems RENAME COLUMN MediumId TO Medium;
            UPDATE HardwareItems SET Medium = (SELECT ' ' || Name FROM SoftwareMedia WHERE Id = Medium);
            ALTER TABLE HardwareItems DROP COLUMN Owner;
            ALTER TABLE HardwareModels RENAME COLUMN ManufacturerId TO Manufacturer;
            UPDATE HardwareModels SET
                NormalizedKey = coalesce((SELECT NormalizedName FROM Manufacturers WHERE Id = Manufacturer), '') || char(10) || NormalizedKey,
                Manufacturer = (SELECT Name FROM Manufacturers WHERE Id = Manufacturer);
            DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%PlatformsAndMedia' OR MigrationId LIKE '%Manufacturers' OR MigrationId LIKE '%Owners' OR MigrationId LIKE '%ManualReferenceDates'
            """);
        using var verified = await Import.VerifyAsync(new MemoryStream(archive), null, None);
        await Import.ReplaceCollectionAsync(verified, None);

        var service = _target.Get<IHardwareService>();
        async Task<HardwareDraft> OpenAsync(string name) =>
            (await service.GetAsync(Assert.Single(await service.SearchAsync(HardwareKind.Software, name, None)).Id, None))!;
        var (nemesis, pacman, elite) = (await OpenAsync("Nemesis"), await OpenAsync("Pac-Man"), await OpenAsync("Elite"));
        Assert.Equal(("MSX", "Cartouche", true), (nemesis.Platform, nemesis.Medium, nemesis.HasSccChip));
        Assert.Equal(("Commodore 64", "Cassette"), (pacman.Platform, pacman.Medium));
        Assert.Equal((null, "Cassette", 2), (elite.Platform, elite.Medium, elite.Compatibilities.Count));
        Assert.NotNull((await service.SaveAsync(elite with { Platform = "BBC Micro" }, true, None)).Id);
        Assert.Equal("BBC Micro", (await OpenAsync("Elite")).Platform);
    }

    [Fact]
    public async Task Typed_manufacturers_become_one_list()
    {
        await AddAsync(_source, new HardwareDraft { Kind = HardwareKind.Machine, Name = "Élan 128", Manufacturer = "Zéphyr" });
        await AddAsync(_source, new HardwareDraft { Kind = HardwareKind.Peripheral, Name = "Souris", Manufacturer = "Zéphyr" });
        await AddAsync(_source, new HardwareDraft { Kind = HardwareKind.Machine, Name = "Sans marque" });
        var archive = await RewriteAsync(WithoutManual + """
            PRAGMA foreign_keys = OFF;
            ALTER TABLE HardwareItems DROP COLUMN Owner;
            ALTER TABLE HardwareModels RENAME COLUMN ManufacturerId TO Manufacturer;
            UPDATE HardwareModels SET
                NormalizedKey = coalesce((SELECT NormalizedName FROM Manufacturers WHERE Id = Manufacturer), '') || char(10) || NormalizedKey,
                Manufacturer = (SELECT Name FROM Manufacturers WHERE Id = Manufacturer);
            UPDATE HardwareModels SET Manufacturer = ' zéphyr ' WHERE Name = 'Souris';
            DELETE FROM Manufacturers;
            DELETE FROM Settings WHERE Key = 'starter-manufacturers-added';
            DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%Manufacturers' OR MigrationId LIKE '%Owners' OR MigrationId LIKE '%ManualReferenceDates'
            """);
        using var verified = await Import.VerifyAsync(new MemoryStream(archive), null, None);
        await Import.ReplaceCollectionAsync(verified, None);

        var list = await _target.Get<IReferenceListService<Manufacturer>>().ListAsync(None);
        Assert.Single(list, entry => entry.Name.Equals("Zéphyr", StringComparison.OrdinalIgnoreCase));
        var service = _target.Get<IHardwareService>();
        async Task<string?> MakerOfAsync(HardwareKind kind, string name) =>
            Assert.Single(await service.SearchAsync(kind, name, None)).Manufacturer;
        Assert.Equal(await MakerOfAsync(HardwareKind.Machine, "Élan"), await MakerOfAsync(HardwareKind.Peripheral, "Souris"));
        Assert.Null(await MakerOfAsync(HardwareKind.Machine, "Sans marque"));
    }

    [Fact]
    public async Task Typed_operating_systems_become_one_list()
    {
        foreach (var name in new[] { "A", "B", "C" })
        {
            await AddAsync(_source, new HardwareDraft { Kind = HardwareKind.Machine, Name = name });
        }

        await AddAsync(_source, new HardwareDraft { Kind = HardwareKind.Software, Name = "Jeu", Compatibilities = [new("MSX", null, null)] });
        var archive = await RewriteAsync(WithoutSystems + """
            UPDATE HardwareItems SET OperatingSystem = ' Zéta 1 ' WHERE ModelId = (SELECT Id FROM HardwareModels WHERE Name = 'A');
            UPDATE HardwareItems SET OperatingSystem = 'zéta 1' WHERE ModelId = (SELECT Id FROM HardwareModels WHERE Name = 'B');
            UPDATE HardwareItems SET OperatingSystem = 'ms-dos 5.0' WHERE ModelId = (SELECT Id FROM HardwareModels WHERE Name = 'C');
            DELETE FROM Settings WHERE Key = 'starter-operating-systems-added'
            """);
        using var verified = await Import.VerifyAsync(new MemoryStream(archive), null, None);
        await Import.ReplaceCollectionAsync(verified, None);

        var service = _target.Get<IHardwareService>();
        async Task<HardwareDraft> OpenAsync(HardwareKind kind, string name) =>
            (await service.GetAsync((await service.SearchAsync(kind, null, None)).Single(item => item.Name == name).Id, None))!;
        var (first, second) = ((await OpenAsync(HardwareKind.Machine, "A")).OperatingSystem, (await OpenAsync(HardwareKind.Machine, "B")).OperatingSystem);
        Assert.Equal("Zéta 1", first, ignoreCase: true);
        Assert.Equal(first, second);
        Assert.Equal("ms-dos 5.0", (await OpenAsync(HardwareKind.Machine, "C")).OperatingSystem);
        Assert.Equal([new CompatibilityDraft("MSX", null, null)], (await OpenAsync(HardwareKind.Software, "Jeu")).Compatibilities);
        var names = (await _target.Get<IReferenceListService<OperatingSystemName>>().ListAsync(None)).Select(entry => entry.Name).ToList();
        Assert.Equal(2, names.Count);

        // Au lancement suivant, la liste est complétée sans doubler les noms déjà saisis.
        await _target.Storage.InitializeAsync(None);
        names = [.. (await _target.Get<IReferenceListService<OperatingSystemName>>().ListAsync(None)).Select(entry => entry.Name)];
        Assert.Single(names, name => name.Equals("MS-DOS 5.0", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Windows 98", names);
    }

    [Fact]
    public async Task Other_files_are_refused()
    {
        Assert.Equal(ImportProblem.NotAnExport, await ProblemAsync([]));
        Assert.Equal(ImportProblem.NotAnExport, await ProblemAsync("bonjour"u8.ToArray()));
        Assert.Equal(ImportProblem.NotAnExport, await ProblemAsync(Archive(("fichiers/" + new string('a', 32) + ".png", Png))));
        Assert.Equal(ImportProblem.NotAnExport, await ProblemAsync(Archive(("collection.db", "pas une base du tout, vraiment pas"u8.ToArray()))));
        Assert.Equal(ImportProblem.NotAnExport, await ProblemAsync(Archive(("collection.db", []))));
    }

    [Theory]
    [InlineData("../piege.txt")]
    [InlineData("fichiers/../../piege.png")]
    [InlineData("fichiers/programme.exe")]
    [InlineData("/etc/piege")]
    public async Task An_archive_cannot_write_elsewhere(string name) =>
        Assert.Equal(ImportProblem.UnsafeContent, await ProblemAsync(Archive((name, Png))));

    [Fact]
    public async Task A_disguised_attachment_is_left_out()
    {
        var archive = await ExportAsync(PersonalDataTreatment.Keep);
        var entries = Entries(archive).Select(entry =>
            entry.Name.StartsWith("fichiers/", StringComparison.Ordinal) ? (entry.Name, "MZ programme"u8.ToArray()) : entry).ToArray();

        using var verified = await Import.VerifyAsync(new MemoryStream(Archive(entries)), null, None);

        Assert.Equal(1, await Import.ReplaceCollectionAsync(verified, None));
        Assert.Empty(Directory.Exists(_target.FilesFolder) ? Directory.GetFiles(_target.FilesFolder) : []);
    }

    private async Task<HardwareSummary> MachineAsync() =>
        Assert.Single(await _target.Get<IHardwareService>().SearchAsync(HardwareKind.Machine, null, None));

    /// <summary>Un refus ne doit rien changer à la collection.</summary>
    private async Task<ImportProblem> ProblemAsync(byte[] archive)
    {
        var refusal = await Assert.ThrowsAsync<ImportRejectedException>(() => Import.VerifyAsync(new MemoryStream(archive), null, None));
        Assert.Equal("Ancienne machine", (await MachineAsync()).Name);
        return refusal.Problem;
    }

    private async Task<byte[]> ExportAsync(PersonalDataTreatment treatment)
    {
        using var content = new MemoryStream();
        var options = new ExportOptions(Enum.GetValues<PersonalData>().ToDictionary(group => group, _ => treatment), "Personne {0}");
        await _source.Get<ICollectionExport>().WriteAsync(content, options, null, None);
        return content.ToArray();
    }

    /// <summary>Défait la dernière mise à jour. SQLite n'enlève pas une colonne liée à une autre table : le lien sort d'abord du texte de la table.</summary>
    private const string WithoutSystems = """
        DROP INDEX IX_HardwareItems_OperatingSystemId;
        DROP INDEX IX_Compatibilities_OperatingSystemId;
        PRAGMA writable_schema = ON;
        UPDATE sqlite_master SET sql = replace(replace(sql, char(13), ''), ',' || char(10) ||
            '    CONSTRAINT "FK_' || name || '_OperatingSystems_OperatingSystemId" FOREIGN KEY ("OperatingSystemId") REFERENCES "OperatingSystems" ("Id") ON DELETE RESTRICT', '')
            WHERE name IN ('HardwareItems', 'Compatibilities');
        PRAGMA writable_schema = RESET;
        ALTER TABLE Compatibilities DROP COLUMN OperatingSystemId;
        ALTER TABLE HardwareItems RENAME COLUMN OperatingSystemId TO OperatingSystem;
        UPDATE HardwareItems SET OperatingSystem = (SELECT Name FROM OperatingSystems WHERE Id = OperatingSystem);
        DROP TABLE OperatingSystems;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%OperatingSystems';

        """;

    /// <summary>Défait toutes les mises à jour depuis celle de la notice.</summary>
    private const string WithoutManual = WithoutSystems + """
        DROP TABLE SavedQueries;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%SavedQueries';
        ALTER TABLE HardwareItems DROP COLUMN IsPersonal;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%PersonalRecords';
        ALTER TABLE HardwareItems DROP COLUMN IsOriginalCopy;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%OriginalCopy';
        DROP TABLE StorageDevices;
        ALTER TABLE HardwareItems DROP COLUMN GraphicsCard;
        ALTER TABLE HardwareItems DROP COLUMN OperatingSystem;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%StorageGraphicsAndSystem';
        DROP INDEX IX_HardwareModels_Kind_NormalizedKey_ManufacturerId_WorkTypeId;
        DROP INDEX IX_HardwareModels_WorkTypeId;
        PRAGMA writable_schema = ON;
        UPDATE sqlite_master SET sql = replace(replace(sql, char(13), ''), ',' || char(10) ||
            '    CONSTRAINT "FK_HardwareModels_WorkTypes_WorkTypeId" FOREIGN KEY ("WorkTypeId") REFERENCES "WorkTypes" ("Id") ON DELETE RESTRICT', '')
            WHERE name = 'HardwareModels';
        PRAGMA writable_schema = RESET;
        ALTER TABLE HardwareModels DROP COLUMN WorkTypeId;
        ALTER TABLE HardwareModels DROP COLUMN Authors;
        ALTER TABLE HardwareModels DROP COLUMN Edition;
        ALTER TABLE HardwareModels DROP COLUMN PageCount;
        ALTER TABLE HardwareModels DROP COLUMN Dimensions;
        ALTER TABLE HardwareItems DROP COLUMN WorkFormat;
        ALTER TABLE HardwareItems DROP COLUMN IsComplete;
        ALTER TABLE HardwareItems DROP COLUMN MissingParts;
        ALTER TABLE HardwareItems DROP COLUMN Languages;
        DROP TABLE WorkTypes;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%Works';
        ALTER TABLE HardwareItems DROP COLUMN Rarity;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%Rarity';
        ALTER TABLE HardwareItems DROP COLUMN Battery;
        ALTER TABLE HardwareItems DROP COLUMN BatteryCount;
        ALTER TABLE HardwareItems DROP COLUMN HasSupply;
        ALTER TABLE HardwareItems DROP COLUMN SupplyVoltage;
        ALTER TABLE HardwareItems DROP COLUMN SupplyConnector;
        ALTER TABLE HardwareItems DROP COLUMN SupplyReference;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%BatteriesAndSupplies';
        DROP INDEX IX_HardwareItems_ManualConditionId;
        PRAGMA writable_schema = ON;
        UPDATE sqlite_master SET sql = replace(sql,
            'CONSTRAINT "FK_HardwareItems_Conditions_ManualConditionId" FOREIGN KEY ("ManualConditionId") REFERENCES "Conditions" ("Id") ON DELETE RESTRICT,', '')
            WHERE name = 'HardwareItems';
        PRAGMA writable_schema = RESET;
        ALTER TABLE HardwareItems DROP COLUMN ManualConditionId;
        ALTER TABLE HardwareItems DROP COLUMN HasOriginalManual;
        ALTER TABLE HardwareItems DROP COLUMN Reference;
        ALTER TABLE HardwareItems DROP COLUMN EnteredOn;
        ALTER TABLE HardwareItems DROP COLUMN UpdatedOn;

        """;

    private async Task<byte[]> RewriteAsync(string sql)
    {
        var entries = Entries(await ExportAsync(PersonalDataTreatment.Keep));
        var path = Path.Combine(_source.Folder, "piege.db");
        await File.WriteAllBytesAsync(path, entries.Single(entry => entry.Name == "collection.db").Content, None);
        Scalar(path, sql);
        var content = await File.ReadAllBytesAsync(path, None);
        return Archive([.. entries.Select(entry => entry.Name == "collection.db" ? (entry.Name, content) : entry)]);
    }

    private static async Task AddAsync(TestDatabase database, HardwareDraft draft) =>
        Assert.NotNull((await database.Get<IHardwareService>().SaveAsync(draft, true, None)).Id);

    private static (string Name, byte[] Content)[] Entries(byte[] archive)
    {
        using var zip = new ZipArchive(new MemoryStream(archive));
        return [.. zip.Entries.Select(entry =>
        {
            using var content = entry.Open();
            using var copy = new MemoryStream();
            content.CopyTo(copy);
            return (entry.FullName, copy.ToArray());
        })];
    }

    private static byte[] Archive(params (string Name, byte[] Content)[] entries)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(content);
            }
        }

        return output.ToArray();
    }

    private static object? Scalar(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Requêtes fixes, écrites dans ces tests.
        command.CommandText = sql;
#pragma warning restore CA2100
        return command.ExecuteScalar();
    }
}
