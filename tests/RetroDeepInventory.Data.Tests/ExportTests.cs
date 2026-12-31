using System.IO.Compression;
using System.Reflection;
using System.Text;
using Microsoft.Data.Sqlite;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Data.Tests;

public sealed class ExportTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    /// <summary>Une valeur reconnaissable par donnée personnelle, avec son groupe.</summary>
    private static readonly Dictionary<string, PersonalData> Secrets = new()
    {
        ["Camille-Vendeur"] = PersonalData.People,
        ["Alix-Proprietaire"] = PersonalData.People,
        ["Dana-Acheteur"] = PersonalData.People,
        ["Sacha-Emprunteur"] = PersonalData.People,
        ["contact-pret"] = PersonalData.ContactsAndPlaces,
        ["lieu-pret"] = PersonalData.ContactsAndPlaces,
        ["contact-vente"] = PersonalData.ContactsAndPlaces,
        ["etagere-cave"] = PersonalData.ContactsAndPlaces,
        ["1234.56"] = PersonalData.Prices,
        ["6543.21"] = PersonalData.Prices,
        ["77.31"] = PersonalData.Prices,
        ["888.12"] = PersonalData.Prices,
        ["source-estimation"] = PersonalData.Prices,
        ["SERIE-42"] = PersonalData.SerialNumbers,
        ["texte-notes"] = PersonalData.FreeTexts,
        ["texte-reparation"] = PersonalData.FreeTexts,
        ["texte-entretien"] = PersonalData.FreeTexts,
        ["texte-precision"] = PersonalData.FreeTexts,
        ["texte-panne"] = PersonalData.FreeTexts,
        ["texte-accessoire"] = PersonalData.FreeTexts,
        ["texte-motif"] = PersonalData.FreeTexts,
        ["texte-pret"] = PersonalData.FreeTexts,
        ["texte-vente"] = PersonalData.FreeTexts,
        ["facture-nom.png"] = PersonalData.Files,
        ["legende-photo"] = PersonalData.Files,
        ["question-privee"] = PersonalData.Conversations,
        ["reponse-privee"] = PersonalData.Conversations,
    };

    private readonly TestDatabase _database = new();

    public static TheoryData<PersonalData> Groups => [.. Enum.GetValues<PersonalData>()];

    public async ValueTask InitializeAsync()
    {
        await _database.Storage.InitializeAsync(None);
        var day = new DateOnly(2026, 3, 4);
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Commodore 64",
            SerialNumber = "SERIE-42",
            Owner = "Alix-Proprietaire",
            Location = "etagere-cave",
            Seller = "Camille-Vendeur",
            PurchasePrice = 1234.56m,
            PurchaseCurrency = "CHF",
            PurchaseDate = day,
            Notes = "texte-notes",
            Modifications = "texte-reparation",
            Faults = [new(day, "texte-panne", null, null, false)],
            Upkeeps = [new("texte-entretien", day, null, "texte-precision")],
            Accessories = [new("Souris", 1, true, null, "texte-accessoire")],
            Estimates = [new(day, 888.12m, null, "CHF", "CH", "source-estimation", null)],
            Loans =
            [
                new() { Borrower = "Sacha-Emprunteur", Contact = "contact-pret", Place = "lieu-pret", Purpose = "texte-motif", Note = "texte-pret", LentOn = day },
                new() { Borrower = "CAMILLE-VENDEUR", LentOn = day },
            ],
            Sale = new(day, 6543.21m, 77.31m, "CHF", "Dana-Acheteur", "contact-vente", "texte-vente"),
            Attachments =
            [
                new(Guid.NewGuid(), AttachmentKind.Photo, "facture-nom.png", true, "legende-photo",
                    new AttachmentSource("facture-nom.png", () => Task.FromResult<Stream>(new MemoryStream(Png)))),
            ],
        };
        var id = (await _database.Get<IHardwareService>().SaveAsync(draft, false, None)).Id;
        Assert.NotNull(id);
        _database.Ai.Parts = ["reponse-privee"];
        await _database.Get<IChatService>().AskAsync(ChatTests.Ask(draft with { Id = id }, "question-privee"), _ => { }, None);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Everything_kept_is_a_complete_copy()
    {
        var export = await ExportAsync(_ => PersonalDataTreatment.Keep);

        Assert.All(Secrets.Keys, secret => Assert.Contains(secret, export.Text, StringComparison.Ordinal));
        Assert.Equal(Png, Assert.Single(export.Files));
    }

    /// <summary>Cherche dans tout le fichier, pages libres comprises, et pas seulement dans les tables.</summary>
    [Theory]
    [MemberData(nameof(Groups))]
    public async Task An_excluded_group_leaves_no_trace_and_the_others_stay(PersonalData group)
    {
        var export = await ExportAsync(candidate =>
            candidate == group ? PersonalDataTreatment.Exclude : PersonalDataTreatment.Keep);

        foreach (var (secret, owner) in Secrets)
        {
            // Exclure les personnes supprime les prêts entiers, avec leur contact et leur motif.
            var isLoanDetail = secret is "contact-pret" or "lieu-pret" or "texte-motif" or "texte-pret";
            if (owner == group)
            {
                Assert.DoesNotContain(secret, export.Text, StringComparison.OrdinalIgnoreCase);
            }
            else if (!(group == PersonalData.People && isLoanDetail))
            {
                Assert.Contains(secret, export.Text, StringComparison.Ordinal);
            }
        }

        Assert.Equal(group == PersonalData.Files ? 0 : 1, export.Files.Count);
    }

    [Fact]
    public async Task A_personal_record_is_kept_or_leaves_no_trace()
    {
        var hardware = _database.Get<IHardwareService>();
        var shared = new HardwareDraft { Kind = HardwareKind.Machine, Name = "Modele-partage", Manufacturer = "Fabricant-partage" };
        var secret = new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Modele-cache",
            Manufacturer = "Fabricant-cache",
            Specs = [new("Puce", "detail-cache")],
            IsPersonal = true,
            Attachments = [new(Guid.NewGuid(), AttachmentKind.Photo, "cache.png", true, null, new AttachmentSource("cache.png", () => Task.FromResult<Stream>(new MemoryStream(Png))))],
        };
        foreach (var draft in new[] { shared, shared with { IsPersonal = true, Reference = "exemplaire-cache" }, secret })
        {
            Assert.NotNull((await hardware.SaveAsync(draft, true, None)).Id);
        }

        var full = await ExportAsync(_ => PersonalDataTreatment.Keep);
        Assert.Equal(2, full.Files.Count);
        Assert.All(["Modele-cache", "Fabricant-cache", "detail-cache", "exemplaire-cache"], text => Assert.Contains(text, full.Text, StringComparison.Ordinal));

        var reduced = await ExportAsync(group => group == PersonalData.Records ? PersonalDataTreatment.Exclude : PersonalDataTreatment.Keep, 2);
        Assert.Single(reduced.Files);
        Assert.DoesNotContain("cache", reduced.Text, StringComparison.OrdinalIgnoreCase);
        Assert.All(["Modele-partage", "Fabricant-partage", "Commodore 64"], text => Assert.Contains(text, reduced.Text, StringComparison.Ordinal));
    }

    /// <summary>Une requête peut citer n'importe quelle donnée retirée ailleurs, comme un vendeur.</summary>
    [Fact]
    public async Task Saved_queries_leave_with_any_personal_data()
    {
        await _database.Get<ISavedQueries>().SaveAsync(
            "requete-privee", CollectionQuery.Read("? vendeur:camille-requete", HardwareKind.Machine, QueryLabels.Words), None);
        foreach (var group in Enum.GetValues<PersonalData>())
        {
            var export = await ExportAsync(candidate => candidate == group ? PersonalDataTreatment.Anonymize : PersonalDataTreatment.Keep);
            Assert.Equal(group == PersonalData.Conversations, export.Text.Contains("requete-privee", StringComparison.Ordinal));
            Assert.Equal(group == PersonalData.Conversations, export.Text.Contains("camille-requete", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Anonymized_people_keep_the_same_neutral_name()
    {
        var export = await ExportAsync(_ => PersonalDataTreatment.Anonymize);

        // Seules les personnes ont un équivalent neutre : le reste est exclu.
        Assert.All(Secrets.Keys, secret => Assert.DoesNotContain(secret, export.Text, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(export.Query("SELECT Seller FROM HardwareItems"), export.Query("SELECT Borrower FROM Loans WHERE \"Order\" = 1"));
        Assert.Equal("4", export.Query(
            "SELECT count(*) FROM (SELECT Owner FROM HardwareItems UNION SELECT Seller FROM HardwareItems UNION SELECT Borrower FROM Loans UNION SELECT Buyer FROM Sales)"));
        Assert.Equal("Commodore 64", export.Query("SELECT Name FROM HardwareModels"));
        Assert.Equal("ok", export.Query("PRAGMA integrity_check"));
        Assert.Null(export.Query("PRAGMA foreign_key_check"));
    }

    [Fact]
    public async Task The_collection_itself_is_not_changed()
    {
        await ExportAsync(_ => PersonalDataTreatment.Exclude);

        var service = _database.Get<IHardwareService>();
        var item = Assert.Single(await service.SearchAsync(HardwareKind.Machine, null, None));
        var draft = await service.GetAsync(item.Id, None);
        Assert.Equal("Camille-Vendeur", draft!.Seller);
        Assert.Single(draft.Attachments);
        Assert.Equal(2, draft.Loans.Count);
    }

    /// <summary>Une donnée ajoutée plus tard doit être classée ici ou marquée comme personnelle.</summary>
    [Fact]
    public void Every_stored_value_is_classified()
    {
        string[] notPersonal =
        [
            "ReferenceEntry.Name", "ReferenceEntry.NormalizedName",
            "HardwareModel.Name", "HardwareModel.NormalizedKey",
            "HardwareModel.Connector", "HardwareModel.Processor", "HardwareModel.Memory", "HardwareModel.Display",
            "HardwareModel.Authors", "HardwareModel.Edition", "HardwareModel.Dimensions", "HardwareItem.Languages",
            "HardwareModel.Sound", "HardwareModel.Ports", "HardwareModel.BuiltInLanguage",
            "ModelSpec.Name", "ModelSpec.Value",
            "Compatibility.MachineName", "Compatibility.NormalizedMachineName",
            "HardwareItem.KeyboardLayout", "HardwareItem.GraphicsCard", "HardwareItem.OperatingSystem", "HardwareItem.Battery", "HardwareItem.SupplyVoltage", "HardwareItem.SupplyConnector", "HardwareItem.SupplyReference", "HardwareItem.Reference", "HardwareItem.EnteredOn", "HardwareItem.UpdatedOn", "HardwareItem.MediumFormat", "HardwareItem.SoftwareVersion", "HardwareItem.SoftwareLanguage",
            "StorageDevice.Type", "StorageDevice.Interface", "StorageDevice.Capacity",
            "Accessory.Name", "Accessory.Function", "Accessory.Characteristics", "Accessory.UsedWith",
            "Loan.LentOn", "Loan.DueOn", "Loan.ReturnedOn", "Sale.SoldOn",
        ];
        Type[] kinds = [typeof(string), typeof(decimal), typeof(DateOnly), typeof(DateTime)];

        var unclassified = typeof(Family).Assembly.GetExportedTypes()
            .Where(type => type.IsClass && !type.IsAssignableTo(typeof(Attribute)) && type.GetCustomAttribute<PersonalDataAttribute>() is null)
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(property => kinds.Contains(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType))
            .Where(property => property.GetCustomAttribute<PersonalDataAttribute>() is null)
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}");

        Assert.Equal(notPersonal.Order(StringComparer.Ordinal), unclassified.Order(StringComparer.Ordinal));
    }

    private async Task<Export> ExportAsync(Func<PersonalData, PersonalDataTreatment> treatment, int excludedRecords = 0)
    {
        using var content = new MemoryStream();
        var options = new ExportOptions(Enum.GetValues<PersonalData>().ToDictionary(group => group, treatment), "Personne {0}");
        Assert.Equal(new ExportResult(0, excludedRecords), await _database.Get<ICollectionExport>().WriteAsync(content, options, null, None));

        using var archive = new ZipArchive(content);
        var files = archive.Entries.Where(entry => entry.FullName.StartsWith("fichiers/", StringComparison.Ordinal)).Select(Read).ToList();
        var database = Read(archive.GetEntry("collection.db")!);
        var path = Path.Combine(_database.Folder, "export.db");
        await File.WriteAllBytesAsync(path, database, None);
        return new Export(path, Encoding.UTF8.GetString(database), files);
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private sealed record Export(string Path, string Text, List<byte[]> Files)
    {
        public string? Query(string sql)
        {
            using var connection = new SqliteConnection($"Data Source={Path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Requêtes fixes, écrites dans ce test.
            command.CommandText = sql;
#pragma warning restore CA2100
            return command.ExecuteScalar()?.ToString();
        }
    }
}
