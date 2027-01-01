using System.Net;
using System.Text.Json;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using SkiaSharp;

namespace RetroDeepInventory.Web.Tests;

public sealed class EditTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateOnly Day = new(2024, 2, 29);
    private readonly TestSite _site = new();

    private IHardwareService Hardware => _site.Get<IHardwareService>();

    public async ValueTask InitializeAsync()
    {
        await _site.InitializeAsync();
        await _site.StartAsync();
    }

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task A_reader_changes_nothing()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        using var browser = await _site.SignInAsync("Visiteur");
        var page = await browser.ReadAsync($"/fiche/{id}");
        Assert.DoesNotContain("/modifier", page, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"file\"", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"/fiche/{id}/modifier")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"/fiche/{id}/dupliquer")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/nouvelle-fiche/machines")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/mot-de-passe", $"/fiche/{id}/modifier", ("_handler", "fiche"), ("nom", "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/mot-de-passe", $"/fiche/{id}/supprimer")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.SendPhotoAsync("/mot-de-passe", $"/fiche/{id}/photos", "a.jpg", Jpeg())).StatusCode);
        Assert.Equal("C64", (await Hardware.GetAsync(id, None))!.Name);
    }

    [Theory]
    [InlineData(HardwareKind.Machine)]
    [InlineData(HardwareKind.Peripheral)]
    [InlineData(HardwareKind.Software)]
    [InlineData(HardwareKind.Work)]
    public async Task Saving_an_open_record_changes_only_what_was_typed(HardwareKind kind)
    {
        var id = await AddAsync(await FullAsync(kind));
        var before = (await Hardware.GetAsync(id, None))!;
        using var browser = await _site.SignInAsync("Zem");
        var page = $"/fiche/{id}/modifier";
        await AssertSavedAsync(await browser.SubmitAsync(page), id);
        Assert.Equal(Json(before), Json(await Hardware.GetAsync(id, None)));

        await AssertSavedAsync(await browser.SubmitAsync(page, null, ("notes", "Vu au grenier"), ("pret.1.a", "Musée"), ("panne.0.retirer", "oui"), ("achat-prix", "12,50")), id);
        var after = (await Hardware.GetAsync(id, None))!;
        Assert.Equal(("Vu au grenier", 12.5m), (after.Notes, after.PurchasePrice));
        Assert.Equal(["Bolo", "Musée"], after.Loans.Select(loan => loan.Borrower));
        Assert.Empty(after.Faults);
        Assert.Equal(
            Json(before with { Notes = null, PurchasePrice = null, Loans = [], Faults = [] }),
            Json(after with { Notes = null, PurchasePrice = null, Loans = [], Faults = [] }));
    }

    [Theory]
    [InlineData(HardwareKind.Machine)]
    [InlineData(HardwareKind.Peripheral)]
    [InlineData(HardwareKind.Software)]
    [InlineData(HardwareKind.Work)]
    public async Task A_duplicate_leaves_out_what_belongs_to_the_first_item(HardwareKind kind)
    {
        var first = await AddAsync(await FullAsync(kind));
        var source = (await Hardware.GetAsync(first, None))!;
        using var browser = await _site.SignInAsync("Zem");
        var page = $"/fiche/{first}/dupliquer";
        Assert.Contains($"href=\"{page}\"", await browser.ReadAsync($"/fiche/{first}"), StringComparison.Ordinal);
        await browser.ReadAsync(page);
        Assert.Single(await Hardware.SearchAsync(kind, null, None));

        var saved = await browser.SubmitAsync(page, null, ("notes", "Le second"));
        var id = Assert.Single(await Hardware.SearchAsync(kind, null, None), item => item.Id != first).Id;
        await AssertSavedAsync(saved, id);
        var copy = (await Hardware.GetAsync(id, None))!;
        Assert.Equal(
            Json(source.Duplicate() with { Notes = "Le second" }),
            Json(copy with { Id = null, EnteredOn = null, UpdatedOn = null }));
        Assert.Equal(Json(source), Json(await Hardware.GetAsync(first, None)));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/fiche/{Guid.NewGuid()}/dupliquer")).StatusCode);
    }

    [Fact]
    public async Task A_change_made_elsewhere_is_not_erased()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        using var browser = await _site.SignInAsync("Zem");
        var page = $"/fiche/{id}/modifier";
        var old = await (await browser.GetAsync(page)).Content.ReadAsStringAsync(None);
        var desktop = (await Hardware.GetAsync(id, None))!;
        Assert.NotNull((await Hardware.SaveAsync(desktop with { Notes = "Depuis le logiciel" }, false, None)).Id);

        var refused = await browser.SubmitAsync(page, old, ("notes", "Depuis le téléphone"));
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("Depuis le téléphone", WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(None)), StringComparison.Ordinal);
        Assert.Equal("Depuis le logiciel", (await Hardware.GetAsync(id, None))!.Notes);
        Assert.True((await Hardware.SaveAsync(desktop, false, None)).IsOutdated);
    }

    [Fact]
    public async Task A_new_record_asks_before_adding_to_the_lists()
    {
        using var browser = await _site.SignInAsync("Zem");
        const string page = "/nouvelle-fiche/machines";
        var asked = await browser.SubmitAsync(page, null, ("nom", "Oric-1"), ("famille", "Tangerine"), ("annee", "1983"));
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var question = await asked.Content.ReadAsStringAsync(None);
        Assert.Contains("name=\"creer\"", question, StringComparison.Ordinal);
        Assert.Empty(await Hardware.SearchAsync(HardwareKind.Machine, null, None));

        var saved = await browser.SubmitAsync(page, question, ("creer", "oui"));
        var item = Assert.Single(await Hardware.SearchAsync(HardwareKind.Machine, null, None));
        await AssertSavedAsync(saved, item.Id);
        var draft = (await Hardware.GetAsync(item.Id, None))!;
        Assert.Equal(("Oric-1", "Tangerine", 1983), (draft.Name, draft.Family, draft.Year));
        Assert.Equal(0, draft.Faults.Count + draft.Loans.Count + draft.Accessories.Count + draft.Estimates.Count + draft.Specs.Count);
    }

    [Fact]
    public async Task A_second_copy_keeps_the_sheet_of_the_first()
    {
        var first = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Amiga 500",
            Manufacturer = "Commodore",
            Year = 1987,
            Memory = "512 Ko",
            Specs = [new SpecDraft("Poids", "2 kg")],
        });
        using var browser = await _site.SignInAsync("Zem");
        await browser.SubmitAsync("/nouvelle-fiche/machines", null, ("nom", "amiga 500"), ("memoire", "1 Mo"));
        Assert.Equal(2, (await Hardware.SearchAsync(HardwareKind.Machine, null, None)).Count);
        var draft = (await Hardware.GetAsync(first, None))!;
        Assert.Equal(("Commodore", 1987, "1 Mo", 1), (draft.Manufacturer, draft.Year, draft.Memory, draft.Specs.Count));
    }

    [Fact]
    public async Task An_msx_cartridge_keeps_its_boxes()
    {
        using var browser = await _site.SignInAsync("Zem");
        const string page = "/nouvelle-fiche/logiciels";
        var refused = await browser.SubmitAsync(page, null, ("nom", "Salamander"), ("support", "Cartouche"), ("scc", "oui"), ("megarom", "oui"));
        var html = await refused.Content.ReadAsStringAsync(None);
        Assert.Contains("role=\"alert\"", html, StringComparison.Ordinal);
        Assert.Empty(await Hardware.SearchAsync(HardwareKind.Software, null, None));

        await browser.SubmitAsync(page, html, ("plate-forme", "MSX"));
        var id = Assert.Single(await Hardware.SearchAsync(HardwareKind.Software, null, None)).Id;
        await AssertSavedAsync(await browser.SubmitAsync($"/fiche/{id}/modifier", null, ("notes", "Relue")), id);
        var draft = (await Hardware.GetAsync(id, None))!;
        Assert.Equal(("MSX", true, true, "Relue"), (draft.Platform, draft.HasSccChip, draft.IsMegaRom, draft.Notes));

        // Une valeur absente de la liste s'écrit dans le champ placé dessous.
        Assert.Contains("<select name=\"plate-forme\"", await browser.ReadAsync(page), StringComparison.Ordinal);
        var asked = await browser.SubmitAsync($"/fiche/{id}/modifier", null, ("support", "-autre-"), ("support-autre", "Cartouche double"));
        await AssertSavedAsync(await browser.SubmitAsync($"/fiche/{id}/modifier", await asked.Content.ReadAsStringAsync(None), ("creer", "oui")), id);
        Assert.Equal("Cartouche double", (await Hardware.GetAsync(id, None))!.Medium);

        await browser.SubmitAsync(page, null, ("nom", "Salamander"), ("plate-forme", "Amiga"));
        await browser.SubmitAsync(page, null, ("nom", "Salamander"), ("plate-forme", "MSX"));
        Assert.Equal(["Amiga", "MSX", "MSX"],
            (await Hardware.SearchAsync(HardwareKind.Software, null, None)).Select(item => item.WorksWith).Order(StringComparer.Ordinal));
        Assert.Contains("MSX", await browser.ReadAsync("/logiciels"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_model_typed_in_a_compatibility_is_proposed_for_the_next_record()
    {
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Peripheral, Name = "Lecteur", Compatibilities = [new("Sony", "HB-75", null)] });
        using var browser = await _site.SignInAsync("Zem");
        Assert.Contains("<option value=\"HB-75\">", await browser.ReadAsync("/nouvelle-fiche/logiciels"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_work_is_entered_in_the_browser()
    {
        using var browser = await _site.SignInAsync("Zem");
        const string page = "/nouvelle-fiche/ouvrages";
        var asked = await browser.SubmitAsync(page, null, ("nom", "Tilt"), ("type-ouvrage", "Magazine"), ("edition", "N° 42"), ("pages", "132"),
            ("format-ouvrage", "Paper"), ("complet", "non"), ("manque", "Couverture"), ("langue-FRANÇAIS", "oui"), ("autres-langues", "Breton"));
        var id = Assert.Single(await Hardware.SearchAsync(HardwareKind.Work, null, None)).Id;
        await AssertSavedAsync(asked, id);
        var draft = (await Hardware.GetAsync(id, None))!;
        Assert.Equal(("Magazine", "N° 42", 132, WorkFormat.Paper), (draft.WorkType, draft.Edition, draft.PageCount, draft.WorkFormat));
        Assert.Equal((false, "Couverture", "Français, Breton"), (draft.IsComplete, draft.MissingParts, draft.Languages));

        await AssertSavedAsync(await browser.SubmitAsync($"/fiche/{id}/modifier", null, ("complet", "oui")), id);
        draft = (await Hardware.GetAsync(id, None))!;
        Assert.Equal((true, null, "Français, Breton"), (draft.IsComplete, draft.MissingParts, draft.Languages));
        Assert.Contains("N° 42", WebUtility.HtmlDecode(await browser.ReadAsync("/ouvrages")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refused_values_stay_on_the_page()
    {
        using var browser = await _site.SignInAsync("Zem");
        foreach (var change in new[] { ("annee", "abc"), ("annee", "3000"), ("achat-date", "hier"), ("nom", "") })
        {
            var refused = await browser.SubmitAsync("/nouvelle-fiche/logiciels", null, ("nom", "Nemesis 2"), ("notes", "<b>à garder</b>"), change);
            var html = await refused.Content.ReadAsStringAsync(None);
            Assert.Contains("role=\"alert\"", html, StringComparison.Ordinal);
            Assert.Contains("<b>à garder</b>", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
            Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        }

        Assert.Empty(await Hardware.SearchAsync(HardwareKind.Software, null, None));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/nouvelle-fiche/autre")).StatusCode);
    }

    [Fact]
    public async Task Photos_are_added_checked_and_removed()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        using var browser = await _site.SignInAsync("Zem");
        var (page, address) = ($"/fiche/{id}", $"/fiche/{id}/photos");
        await AssertSavedAsync(await browser.SendPhotoAsync(page, address, "avant.jpg", Jpeg()), id);
        await AssertSavedAsync(await browser.SendPhotoAsync(page, address, "../arriere.jpg", Jpeg()), id);
        var refused = await browser.SendPhotoAsync(page, address, "virus.jpg", "MZ pas une image"u8.ToArray());
        Assert.Contains("refus=ContentMismatch", refused.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Contains("virus.jpg", await browser.ReadAsync(refused.Headers.Location.OriginalString), StringComparison.Ordinal);

        var photos = (await Hardware.GetAsync(id, None))!.Attachments;
        Assert.Equal([("avant.jpg", true), ("arriere.jpg", false)], photos.Select(photo => (photo.FileName, photo.IsMain)));
        await AssertSavedAsync(await browser.SubmitAsync($"{page}/modifier", null,
            ($"fichier.{photos[0].Id}.retirer", "oui"), ($"fichier.{photos[1].Id}.legende", "Dos")), id);
        var left = Assert.Single((await Hardware.GetAsync(id, None))!.Attachments);
        Assert.Equal((photos[1].Id, true, "Dos"), (left.Id, left.IsMain, left.Caption));

        await browser.PostAsync(page, $"{page}/supprimer");
        Assert.Null(await Hardware.GetAsync(id, None));
    }

    [Fact]
    public async Task Documents_are_added_and_opened_only_by_accounts_that_see_personal_data()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        using var browser = await _site.SignInAsync("Zem");
        var (page, address) = ($"/fiche/{id}", $"/fiche/{id}/documents");
        var pdf = "%PDF-1.4 essai"u8.ToArray();
        await AssertSavedAsync(await browser.SendPhotoAsync(page, address, "Facture été.pdf", pdf, "documents"), id);
        await AssertSavedAsync(await browser.SendPhotoAsync(page, address, "note.txt", "<script>alert(1)</script>"u8.ToArray(), "documents"), id);
        var refused = await browser.SendPhotoAsync(page, address, "page.html", "<html>"u8.ToArray(), "documents");
        Assert.Contains("refus=UnsupportedType", refused.Headers.Location!.OriginalString, StringComparison.Ordinal);

        var files = (await Hardware.GetAsync(id, None))!.Attachments;
        Assert.All(files, file => Assert.Equal((AttachmentKind.Document, false), (file.Kind, file.IsMain)));
        string Link(int index) => $"{page}/document/{files[index].Id}";
        var record = await browser.ReadAsync(page);
        Assert.Contains(Link(0), record, StringComparison.Ordinal);
        Assert.Contains("Facture été.pdf", record, StringComparison.Ordinal);

        var opened = await browser.GetAsync(Link(0));
        Assert.Equal(pdf, await opened.Content.ReadAsByteArrayAsync(None));
        Assert.Equal(("application/pdf", "inline", "Facture été.pdf"),
            (opened.Content.Headers.ContentType!.MediaType, opened.Content.Headers.ContentDisposition!.DispositionType, opened.Content.Headers.ContentDisposition.FileNameStar));
        var text = await browser.GetAsync(Link(1));
        Assert.Equal(("application/octet-stream", "attachment"), (text.Content.Headers.ContentType!.MediaType, text.Content.Headers.ContentDisposition!.DispositionType));
        Assert.Equal("nosniff", Assert.Single(text.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"{page}/photo/{files[0].Id}")).StatusCode);

        using var visitor = await _site.SignInAsync("Visiteur");
        Assert.DoesNotContain("Facture", await visitor.ReadAsync(page), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(Link(0))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await visitor.SendPhotoAsync("/mot-de-passe", address, "a.pdf", pdf, "documents")).StatusCode);
        using var stranger = _site.Open();
        Assert.Equal(HttpStatusCode.Redirect, (await stranger.GetAsync(Link(0))).StatusCode);

        await AssertSavedAsync(await browser.SubmitAsync($"{page}/modifier", null,
            ($"fichier.{files[0].Id}.legende", "Achat"), ($"fichier.{files[1].Id}.retirer", "oui")), id);
        Assert.Equal("Achat", Assert.Single((await Hardware.GetAsync(id, None))!.Attachments).Caption);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(Link(1))).StatusCode);
    }

    private static async Task AssertSavedAsync(HttpResponseMessage answer, Guid id)
    {
        Assert.True(answer.StatusCode == HttpStatusCode.Redirect, await answer.Content.ReadAsStringAsync(None));
        Assert.EndsWith($"/fiche/{id}?enregistre=1", answer.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    private static string Json(HardwareDraft? draft) => JsonSerializer.Serialize(draft);

    private static byte[] Jpeg()
    {
        using var image = new SKBitmap(8, 8);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
        return data.ToArray();
    }

    private async Task<Guid> AddAsync(HardwareDraft draft) => (await Hardware.SaveAsync(draft, createMissingEntries: true, None)).Id!.Value;

    /// <summary>Toutes les valeurs que ce genre de fiche peut avoir.</summary>
    private async Task<HardwareDraft> FullAsync(HardwareKind kind)
    {
        var states = await _site.Get<IReferenceListService<Condition>>().ListAsync(None);
        var (good, bad) = (states[0].Id, states[^1].Id);
        var draft = new HardwareDraft
        {
            Kind = kind,
            Name = "Modèle « A » & B",
            Manufacturer = "Fabricant",
            Year = 1985,
            Specs = [new("Poids", "2 kg\nà vide"), new("Couleur", "Beige")],
            SerialNumber = "0042",
            Reference = "RC-742",
            Owner = "Alix",
            Working = WorkingState.PartlyWorking,
            Rarity = Rarity.VeryRare,
            IsPersonal = true,
            ConditionId = good,
            HasOriginalBox = true,
            BoxConditionId = bad,
            HasOriginalManual = true,
            ManualConditionId = bad,
            Location = "Grenier",
            PurchasePrice = 40.05m,
            PurchaseCurrency = "EUR",
            PurchaseDate = Day,
            Seller = "Marché",
            Notes = "Ligne 1\nLigne 2",
            Faults = [new(Day, "Écran noir", "Alimentation", "Fusible", true)],
            Upkeeps = [new("Nettoyer", Day, null, "Doucement"), new("Pile", null, Day, null)],
            Loans = [new() { Borrower = "Bolo", Contact = "a@b.ch", Purpose = "Expo", Place = "Lausanne", LentOn = Day, DueOn = Day, ReturnedOn = Day, ConditionBeforeId = good, ConditionAfterId = bad, Note = "Bien" }],
            Accessories = [new("Souris", 2, true, good, "Grise", "Pointer", "DE-9", "Atari"), new("Notice", 1, false, null, null)],
            Estimates = [new(Day, 100, 150.5m, "GBP", "GB", "Vente", "Rare"), new(Day.AddDays(-1), 90, null, "CHF", "CH", null, null)],
            Sale = new(Day, 200, 9.9m, "USD", "Ana", "ana@b.ch", "Envoyé"),
        };
        return kind switch
        {
            HardwareKind.Machine => draft with { Family = "Atari", Category = "Ordinateur", Processor = "68000", Memory = "1 Mo", Display = "640×400", Sound = "YM2149", Ports = "MIDI\nRS-232", BuiltInLanguage = "BASIC", KeyboardLayout = "QWERTZ", GraphicsCard = "ATI Rage 128", OperatingSystem = "Mac OS 9", Storages = [new("Disque dur", "IDE", "120 Go"), new("Disque dur", "SCSI", "50 Go")], Battery = "CR2032", BatteryCount = 4, HasSupply = true, SupplyVoltage = "9 V alternatif (CA)", SupplyConnector = "DIN 7 broches", SupplyReference = "PSU 251053-01", Modifications = "TOS 2.06" },
            HardwareKind.Peripheral => draft with { Family = "Atari", PeripheralType = "Lecteur", Connector = "DB-25", Display = "Voyant", Sound = "Aucun", Ports = "DMA", KeyboardLayout = "AZERTY", Storages = [new("Lecteur Zip", null, "100 Mo")], Battery = "LR6 (AA)", BatteryCount = 6, SupplyVoltage = "12 V continu (CC)", Modifications = "Gotek", Compatibilities = [new("Atari", "520 ST", "Câble")] },
            HardwareKind.Work => draft with
            {
                WorkType = "Magazine", Edition = "N° 12", Authors = "A. Dupont, B. Martin", PageCount = 96, Dimensions = "A4", WorkFormat = WorkFormat.Paper,
                IsComplete = false, MissingParts = "Pages 3 et 4", Languages = "Français, Breton", Compatibilities = [new("Atari", "520 ST", null)],
                SerialNumber = null, Working = WorkingState.Unknown, HasOriginalBox = false, BoxConditionId = null, HasOriginalManual = false,
                ManualConditionId = null, Faults = [], Upkeeps = [], Accessories = [],
            },
            _ => draft with { SoftwareType = "Jeu", SoftwareGenre = "Tir", Platform = "MSX2", Medium = "Cartouche", MediumCount = 2, MediumFormat = "128 Ko", HasSccChip = true, IsMegaRom = true, SoftwareVersion = "1.0", SoftwareLanguage = "Japonais", IsOriginalCopy = false, Compatibilities = [new("MSX", null, "64 Ko", "MSX-DOS"), new(null, null, null, "CP/M")] },
        };
    }
}
