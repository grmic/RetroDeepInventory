using System.Net;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using SkiaSharp;

namespace RetroDeepInventory.Web.Tests;

public sealed class AiTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestSite _site = new();

    private IHardwareService Hardware => _site.Get<IHardwareService>();

    public async ValueTask InitializeAsync()
    {
        await _site.InitializeAsync();
        await _site.StartAsync();
        _site.ChooseModel();
    }

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task A_sentence_becomes_criteria_that_can_be_removed()
    {
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64", Family = "Commodore", Year = 1982 });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500", Family = "Commodore", Year = 1987 });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Oric-1", Manufacturer = "Tangerine", Year = 1983 });
        using var browser = await _site.SignInAsync("Visiteur");
        var (address, page) = await browser.FollowAsync(await browser.PostAsync(
            "/machines", "/recherche", ("page", "/machines"), ("mots", "mes Commodore d’avant 1985"), ("avec", "ia")));
        Assert.Contains("machine=Commodore", address, StringComparison.Ordinal);
        Assert.Contains("C64", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Amiga 500", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Oric-1", page, StringComparison.Ordinal);
        Assert.Contains("value=\"mes Commodore d’avant 1985\"", page, StringComparison.Ordinal);

        var chips = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(page).QuerySelectorAll(".chips a.button").Select(link => link.GetAttribute("href")!).ToList();
        Assert.Equal(2, chips.Count);
        Assert.Contains("Amiga 500", await browser.ReadAsync(chips.Single(link => !link.Contains("jusque", StringComparison.Ordinal))), StringComparison.Ordinal);
        Assert.Contains("Oric-1", await browser.ReadAsync(chips.Single(link => !link.Contains("machine=", StringComparison.Ordinal))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_search_shows_the_word_search_and_says_why()
    {
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Spectrum", Notes = "mon vieux bidule gris avec son manuel" });
        _site.Ai.Problem = LookupProblem.Unreachable;
        using var browser = await _site.SignInAsync("Zem");
        var (address, page) = await browser.FollowAsync(await browser.PostAsync(
            "/machines", "/recherche", ("page", "/machines"), ("mots", "mon vieux spectrum avec son bidule gris"), ("avec", "ia")));
        Assert.StartsWith("/machines?mots=mon%20vieux%20spectrum", address, StringComparison.Ordinal);
        Assert.Contains("demande=", address, StringComparison.Ordinal);
        Assert.Contains("L’IA ne répond pas", page, StringComparison.Ordinal);
        Assert.Contains("Spectrum", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_search_never_confirms_a_hidden_location()
    {
        Assert.Equal(ReferenceListOutcome.Success, await _site.Get<IReferenceListService<Location>>().AddAsync("Cave secrète", None));
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64", Location = "Cave secrète" });
        async Task<string> SearchAsync(string name)
        {
            using var browser = await _site.SignInAsync(name);
            return (await browser.FollowAsync(await browser.PostAsync(
                "/machines", "/recherche", ("page", "/machines"), ("mots", "cave secrète"), ("avec", "ia")))).Address;
        }

        Assert.Contains("lieu=", await SearchAsync("Zem"), StringComparison.Ordinal);
        Assert.DoesNotContain("lieu=", await SearchAsync("Visiteur"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Found_values_enter_the_record_only_once_accepted()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "FS-A1", Memory = "64 Ko" });
        (_site.Ai.Fields["Processor"], _site.Ai.Fields["Memory"]) = ("Z80", "128 Ko");
        _site.Get<AppSettings>().AllowsInternet = true;
        _site.Internet.Pages.Add(new WebPage("fr", "FS-A1", new Uri("https://fr.wikipedia.org/wiki/FS-A1"), IsLikely: true));
        using var browser = await _site.SignInAsync("Zem");
        var edit = $"/fiche/{id}/modifier";
        var (address, page) = await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("notes", "Pas encore enregistré"), ("remplir", "ia")));
        Assert.StartsWith($"{edit}?demande=", address, StringComparison.Ordinal);
        Assert.Contains("L’IA a lu l’article", page, StringComparison.Ordinal);
        Assert.Contains("Pas encore enregistré", page, StringComparison.Ordinal);
        Assert.Null((await Hardware.GetAsync(id, None))!.Processor);

        // Une valeur déjà saisie n'est pas cochée d'avance.
        var raw = await (await browser.GetAsync(address)).Content.ReadAsStringAsync(None);
        var accepted = await browser.SubmitAsync(address, raw, ("remplir", "accepter"));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var form = await accepted.Content.ReadAsStringAsync(None);
        Assert.DoesNotContain("proposition.", form, StringComparison.Ordinal);
        Assert.Null((await Hardware.GetAsync(id, None))!.Processor);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SubmitAsync(address, form, ("remplir", null))).StatusCode);
        var saved = (await Hardware.GetAsync(id, None))!;
        Assert.Equal(("Z80", "64 Ko", "Pas encore enregistré"), (saved.Processor, saved.Memory, saved.Notes));
    }

    [Fact]
    public async Task From_memory_the_ai_fills_only_empty_fields_of_an_item_it_knows()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "FS-A1", Memory = "64 Ko" });
        (_site.Ai.Fields["Processor"], _site.Ai.Fields["Memory"]) = ("Z80", "128 Ko");
        using var browser = await _site.SignInAsync("Zem");
        var edit = $"/fiche/{id}/modifier";
        _site.Ai.Fields["certitude"] = "inconnu";
        var (_, unknown) = await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia")));
        Assert.Contains("L’IA ne connaît pas assez cet objet", unknown, StringComparison.Ordinal);
        Assert.DoesNotContain("proposition.", unknown, StringComparison.Ordinal);

        _site.Ai.Fields["certitude"] = "connu";
        var (_, known) = await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia")));
        Assert.Contains("L’IA a répondu de mémoire", known, StringComparison.Ordinal);
        Assert.Contains("Z80", known, StringComparison.Ordinal);
        Assert.DoesNotContain("128 Ko", known, StringComparison.Ordinal);
        Assert.Contains(_site.Ai.Received, text => text.Contains("Mémoire : 64 Ko", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_photo_is_sent_only_when_allowed_and_without_its_hidden_data()
    {
        var photos = new List<AttachmentDraft> { Photo("face.png", 1, isMain: true), Photo("dos.png", 2, isMain: false) };
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Software, Name = "Opposing Force", Attachments = photos });
        var saved = (await Hardware.GetAsync(id, None))!.Attachments;
        _site.Ai.Fields["certitude"] = "inconnu";
        _site.Ai.Fields["Year"] = "1999";
        using var browser = await _site.SignInAsync("Zem");
        var edit = $"/fiche/{id}/modifier";

        await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia")));
        Assert.Empty(_site.Ai.Photos);

        await browser.PostAsync("/configuration/ia", "/configuration/ia", ("_handler", "photo"), ("photo", "oui"));
        Assert.True(_site.Get<AppSettings>().SendsPhoto);
        Assert.Contains("dos.png", await browser.ReadAsync(edit), StringComparison.Ordinal);
        var (_, page) = await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia")));
        Assert.Contains("L’IA a aussi lu la photo", page, StringComparison.Ordinal);
        Assert.Contains("1999", page, StringComparison.Ordinal);
        await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia"), ("photo-ia", saved.Single(photo => !photo.IsMain).Id.ToString())));
        await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia"), ("photo-ia", "aucune")));
        Assert.Equal([1, 2], _site.Ai.Photos.Select(photo => SKBitmap.Decode(photo).Width));
        Assert.All(_site.Ai.Photos, photo => Assert.Equal([0xFF, 0xD8], photo[..2]));

        _site.Ai.Sees = false;
        var (_, blind) = await browser.FollowAsync(await browser.SubmitAsync(edit, null, ("remplir", "ia")));
        Assert.Contains("ne lit pas les images", blind, StringComparison.Ordinal);
        Assert.Equal(2, _site.Ai.Photos.Count);
    }

    private static AttachmentDraft Photo(string name, int width, bool isMain) => new(
        Guid.CreateVersion7(), AttachmentKind.Photo, name, isMain, null, new AttachmentSource(name, () => Task.FromResult<Stream>(new MemoryStream(Picture(width)))));

    private static byte[] Picture(int width)
    {
        using var image = new SKBitmap(width, 1);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Fact]
    public async Task A_rare_item_is_filled_from_pages_found_elsewhere()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "PB-300", Manufacturer = "Casio" });
        (_site.Get<AppSettings>().AllowsInternet, _site.Get<AppSettings>().WebSearchKey) = (true, "tvly-secret");
        _site.Search.Pages.Add(new FoundPage("PB-300", new Uri("https://www.pocket.test/pb300"), "Sorti en 1983."));
        _site.Ai.Fields["Year"] = "1983";
        using var browser = await _site.SignInAsync("Zem");
        var (_, page) = await browser.FollowAsync(await browser.SubmitAsync($"/fiche/{id}/modifier", null, ("remplir", "ia")));
        Assert.Contains("trouvées avec Tavily", page, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.pocket.test/pb300\"", page, StringComparison.Ordinal);
        Assert.Contains("proposition.", page, StringComparison.Ordinal);
        Assert.Contains(_site.Ai.Received, text => text.Contains("Sorti en 1983.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Internet_needs_the_owner_and_a_doubtful_article_a_choice()
    {
        _site.Internet.Pages.Add(new WebPage("fr", "Panasonic", new Uri("https://fr.wikipedia.org/wiki/Panasonic"), IsLikely: false));
        _site.Internet.Pages.Add(new WebPage("fr", "MSX2+", new Uri("https://fr.wikipedia.org/wiki/MSX2"), IsLikely: false));
        using var browser = await _site.SignInAsync("Zem");
        const string page = "/nouvelle-fiche/machines";
        var closed = await browser.SubmitAsync(page, null, ("nom", "FS-A1WSX"), ("remplir", "internet"));
        Assert.Contains("ne sont pas autorisées", WebUtility.HtmlDecode(await closed.Content.ReadAsStringAsync(None)), StringComparison.Ordinal);

        _site.Get<AppSettings>().AllowsInternet = true;
        var (address, choice) = await browser.FollowAsync(await browser.SubmitAsync(page, null, ("nom", "FS-A1WSX"), ("remplir", "internet")));
        Assert.Contains("Aucun article ne porte ce nom", choice, StringComparison.Ordinal);
        Assert.Contains("value=\"FS-A1WSX\"", choice, StringComparison.Ordinal);
        var (_, read) = await browser.FollowAsync(await browser.SubmitAsync(address, null, ("article", "1"), ("remplir", "article")));
        Assert.Contains("Z80 selon MSX2+", read, StringComparison.Ordinal);
        Assert.Empty(await Hardware.FindAsync(HardwareKind.Machine, new(), None));
    }

    [Fact]
    public async Task The_owner_saves_a_search_key_and_the_answer_names_its_pages()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "FS-A1" });
        using var browser = await _site.SignInAsync("Zem");
        _site.Get<AppSettings>().AllowsInternet = true;
        const string settings = "/configuration/ia";
        async Task<string> SendAsync(params (string, string)[] fields) => WebUtility.HtmlDecode(
            await (await browser.PostAsync(settings, settings, [.. fields, ("_handler", "recherche")])).Content.ReadAsStringAsync(None));
        Assert.Contains("Lis d’abord l’avertissement", await SendAsync(("cle", "tvly-secret")), StringComparison.Ordinal);
        Assert.Empty(_site.Search.Received);
        var saved = await SendAsync(("cle", "tvly-secret"), ("compris", "oui"));
        Assert.Contains("Crédits utilisés : 12 sur", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("tvly-secret", saved + await browser.ReadAsync(settings) + await browser.ReadAsync("/configuration/journaux"), StringComparison.Ordinal);

        _site.Search.Pages.Add(new FoundPage("MSX", new Uri("https://www.msx.org/wiki"), "Sorti en 1986."));
        (_site.Ai.Fields["chercher"], _site.Ai.Fields["question_en_anglais"]) = ("oui", "When was the FS-A1 released?");
        var chat = $"/fiche/{id}/discussion";
        var (_, answer) = await browser.FollowAsync(await browser.PostAsync(chat, chat, ("question", "Quelle année ?"), ("internet", "oui")));
        Assert.Contains("href=\"https://www.msx.org/wiki\"", answer, StringComparison.Ordinal);
        Assert.Contains("« When was the FS-A1 released? »", answer, StringComparison.Ordinal);
        _site.Search.Problem = LookupProblem.NoCredit;
        var (_, alone) = await browser.FollowAsync(await browser.PostAsync(chat, chat, ("question", "Quel prix ?"), ("internet", "oui")));
        Assert.Contains("n’a plus de crédit", alone, StringComparison.Ordinal);
        Assert.DoesNotContain("Quel prix ?</textarea>", alone, StringComparison.Ordinal);

        await SendAsync(("cle", ""), ("supprimer", "oui"));
        Assert.Null(_site.Get<AppSettings>().WebSearchKey);
        Assert.DoesNotContain("name=\"internet\"", await browser.ReadAsync(chat), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_reader_who_may_use_the_ai_talks_without_changing_the_collection()
    {
        var id = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "C64",
            Seller = "Vendeur caché",
            Faults = [new FaultDraft(new DateOnly(2024, 1, 1), "Panne cachée", null, null, false)],
        });
        using var browser = await _site.SignInAsync("Curieux");
        Assert.Contains("/discussion", await browser.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
        Assert.DoesNotContain("Panne cachée", await browser.ReadAsync($"/fiche/{id}/discussion"), StringComparison.Ordinal);
        var (address, page) = await browser.FollowAsync(await browser.PostAsync(
            $"/fiche/{id}/discussion", $"/fiche/{id}/discussion", ("question", "Quel jeu essayer ?")));
        Assert.Contains("Quel jeu essayer ?", page, StringComparison.Ordinal);
        Assert.Contains("Vérifie les <b>condensateurs</b> d'abord.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", await (await browser.GetAsync(address)).Content.ReadAsStringAsync(None), StringComparison.Ordinal);
        Assert.DoesNotContain(_site.Ai.Received, text => text.Contains("cach", StringComparison.Ordinal));
        Assert.Empty(await _site.Get<IChatService>().ListAsync(id, None));

        // Ses conversations ne se voient pas depuis un autre compte.
        using var owner = await _site.SignInAsync("Zem");
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(address.Split('#')[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"/fiche/{id}/modifier")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/", $"/fiche/{id}/supprimer")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/comptes")).StatusCode);
    }

    [Fact]
    public async Task A_simple_reader_does_not_talk_to_the_ai()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        using var browser = await _site.SignInAsync("Visiteur");
        Assert.DoesNotContain("/discussion", await browser.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync($"/fiche/{id}/discussion")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/", $"/fiche/{id}/discussion", ("question", "Bonjour ?"))).StatusCode);
        Assert.Empty(_site.Ai.Received);
    }

    [Fact]
    public async Task The_owner_shares_conversations_with_the_application_and_gets_help_on_a_fault()
    {
        var id = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "C64",
            Faults = [new FaultDraft(new DateOnly(2024, 1, 1), "Écran noir", "Fusible changé", null, false)],
        });
        using var browser = await _site.SignInAsync("Zem");
        var chat = $"/fiche/{id}/discussion";
        Assert.Contains("Écran noir", await browser.ReadAsync(chat), StringComparison.Ordinal);
        var (address, _) = await browser.FollowAsync(await browser.PostAsync(chat, chat, ("panne", "0")));
        var conversation = Assert.Single(await _site.Get<IChatService>().ListAsync(id, None));
        Assert.Equal($"{chat}/{conversation.Id}#fin", address);
        Assert.Contains("Fusible changé", (await _site.Get<IChatService>().ReadAsync(conversation.Id, None))[0].Text, StringComparison.Ordinal);

        address = address.Split('#')[0];
        await browser.FollowAsync(await browser.PostAsync(address, chat, ("conversation", $"{conversation.Id}"), ("question", "Et ensuite ?")));
        Assert.Equal(4, (await _site.Get<IChatService>().ReadAsync(conversation.Id, None)).Count);
        await browser.PostAsync(address, $"{address}/renommer", ("titre", "Alimentation"));
        Assert.Equal("Alimentation", Assert.Single(await _site.Get<IChatService>().ListAsync(id, None)).Title);

        // La conversation d'une fiche ne se change pas depuis une autre.
        var other = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500" });
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PostAsync(address, $"/fiche/{other}/discussion/{conversation.Id}/supprimer")).StatusCode);
        await browser.PostAsync(address, $"{address}/supprimer");
        Assert.Empty(await _site.Get<IChatService>().ListAsync(id, None));
    }

    [Fact]
    public async Task A_long_answer_shows_a_waiting_page_and_can_be_stopped()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        _site.Ai.IsEndless = true;
        using var browser = await _site.SignInAsync("Zem");
        var chat = $"/fiche/{id}/discussion";
        var request = (await browser.PostAsync(chat, chat, ("question", "Une longue histoire ?"))).Headers.Location!.OriginalString;
        var waiting = await browser.ReadAsync(request);
        Assert.Contains("http-equiv=\"refresh\"", waiting, StringComparison.Ordinal);
        Assert.Contains("Vérifie les", waiting, StringComparison.Ordinal);
        using var other = await _site.SignInAsync("Curieux");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(request)).StatusCode);

        var (_, page) = await browser.FollowAsync(await browser.PostAsync(request, $"{request}/arreter"));
        Assert.Contains("[…]", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_lost_question_comes_back()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        _site.Ai.Problem = LookupProblem.UnusableModel;
        using var browser = await _site.SignInAsync("Zem");
        var chat = $"/fiche/{id}/discussion";
        var (_, page) = await browser.FollowAsync(await browser.PostAsync(chat, chat, ("question", "Ma question ?")));
        Assert.Contains("Ce modèle est introuvable", page, StringComparison.Ordinal);
        Assert.Contains("Ma question ?</textarea>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_model_the_pages_say_where_to_choose_one()
    {
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        _site.Get<AppSettings>().AiModel = null;
        using var browser = await _site.SignInAsync("Zem");
        Assert.DoesNotContain("value=\"ia\"", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
        Assert.Contains("Aucun modèle d’IA", await browser.ReadAsync($"/fiche/{id}/discussion"), StringComparison.Ordinal);
        var refused = await browser.SubmitAsync($"/fiche/{id}/modifier", null, ("remplir", "ia"));
        Assert.Contains("Aucun modèle d’IA", WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(None)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_new_role_survives_export_and_is_offered()
    {
        using var browser = await _site.SignInAsync("Zem");
        Assert.Contains("Lecteur et utilisateur IA", await browser.ReadAsync("/comptes"), StringComparison.Ordinal);
        using var archive = new MemoryStream();
        await _site.Get<IAccountArchive>().ExportAsync(archive, TestSite.Password, None);
        archive.Position = 0;
        Assert.Null(await _site.Get<IAccountArchive>().ImportAsync(archive, TestSite.Password, None));
        Assert.Contains(await _site.Accounts.ListAsync(None), account => account.Can(AccountRights.TalkToAi) && account is { Name: "Curieux", IsAdministrator: false, SeesPersonalData: false });
    }

    private async Task<Guid> AddAsync(HardwareDraft draft) => (await Hardware.SaveAsync(draft, true, None)).Id!.Value;
}
