using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using SkiaSharp;

namespace RetroDeepInventory.Web.Tests;

public sealed class SiteTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestSite _site = new();

    public ValueTask InitializeAsync() => _site.InitializeAsync();

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task No_server_without_an_administrator()
    {
        Assert.Null(await _site.Accounts.AddAsync("Visiteur", AccountRole.Consultation, TestSite.Password, false, None));
        var refused = await Assert.ThrowsAsync<WebServerException>(() => _site.Server.StartAsync(0, true, None));
        Assert.Equal(WebServerProblem.NoAdministrator, refused.Problem);
        Assert.False(_site.Server.IsRunning);
    }

    [Fact]
    public async Task A_busy_port_is_named_as_such()
    {
        await _site.StartAsync();
        var port = _site.Server.Addresses[0].Port;
        await _site.Server.StopAsync(None);
        using var other = new TcpListener(IPAddress.Loopback, port);
        other.Start();
        var refused = await Assert.ThrowsAsync<WebServerException>(() => _site.Server.StartAsync(port, true, None));
        Assert.Equal(WebServerProblem.PortInUse, refused.Problem);
    }

    [Fact]
    public async Task Everything_asks_for_an_account()
    {
        await _site.StartAsync();
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        using var browser = _site.Open();
        foreach (var path in new[] { "/", "/machines", "/logiciels?mots=a", $"/fiche/{id}", $"/fiche/{id}/photo/{Guid.NewGuid()}", "/mot-de-passe", "/exporter/machines?fichier=Csv", $"/fiche/{id}/exporter?fichier=Pdf" })
        {
            var answer = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
            Assert.Contains("/connexion?retour=", answer.Headers.Location!.OriginalString, StringComparison.Ordinal);
        }

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/habillage/site.css")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/habillage/..%2Fsite.css")).StatusCode);
    }

    [Fact]
    public async Task A_refused_request_explains_itself_instead_of_an_empty_page()
    {
        await _site.StartAsync();
        using var owner = await _site.SignInAsync("Zem");
        using var visitor = await _site.SignInAsync("Visiteur");
        using var before = _site.Open();
        owner.Speak("fr");
        visitor.Speak("fr");
        before.Speak("fr");

        // Un redémarrage du serveur rend inutilisable une page de connexion restée ouverte.
        var expired = await before.SendAsync("/connexion", ("name", "Zem"), ("password", TestSite.Password));
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64" });
        foreach (var (answer, status, text) in new[]
        {
            (expired, HttpStatusCode.BadRequest, "Web_ProblemExpired"),
            (await owner.GetAsync("/n/existe/pas"), HttpStatusCode.NotFound, "Web_ProblemMissing"),
            (await visitor.GetAsync($"/fiche/{id}/modifier"), HttpStatusCode.Forbidden, "Web_ProblemForbidden"),
        })
        {
            Assert.Equal(status, answer.StatusCode);
            Assert.Contains(Texts.Get(text), WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync(None)), StringComparison.Ordinal);
            Assert.Contains("default-src 'none'", string.Join(' ', answer.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_computer_stays_awake_where_the_system_allows_it()
    {
        using var wake = WakeLock.TryTake();
        Assert.Equal(!OperatingSystem.IsLinux(), wake is not null);
        if (wake is null)
        {
            return;
        }

        Assert.True(wake.IsActive);
        if (OperatingSystem.IsMacOS())
        {
            // « pmset » montre ce que macOS a vraiment accepté.
            var accepted = string.Empty;
            for (var tries = 0; tries < 50 && !accepted.Contains("caffeinate", StringComparison.Ordinal); tries++)
            {
                await Task.Delay(100, None);
                using var tool = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/pmset", ["-g", "assertions"]) { RedirectStandardOutput = true })!;
                accepted = await tool.StandardOutput.ReadToEndAsync(None);
            }

            Assert.Contains("caffeinate", accepted, StringComparison.Ordinal);
        }

        wake.Dispose();
        Assert.False(OperatingSystem.IsWindows() && wake.IsActive);
    }

    [Fact]
    public async Task Many_large_photos_are_all_shown()
    {
        await _site.StartAsync();
        using var bitmap = new SKBitmap(4000, 3000);
        bitmap.Erase(SKColors.SteelBlue);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 80);
        var photos = Enumerable.Range(0, 12).Select(index => new AttachmentDraft(
            Guid.CreateVersion7(), AttachmentKind.Photo, $"{index}.jpg", index == 0, null, Source($"{index}.jpg", encoded.ToArray()))).ToList();
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "C64", Attachments = photos });
        using var owner = await _site.SignInAsync("Zem");
        foreach (var (query, side) in new[] { ("?mini=true", 320), (string.Empty, 1600) })
        {
            var answers = await Task.WhenAll(photos.Select(photo => owner.GetAsync($"/fiche/{id}/photo/{photo.Id}{query}")));
            foreach (var answer in answers)
            {
                using var shown = SKBitmap.Decode(await answer.Content.ReadAsByteArrayAsync(None));
                Assert.Equal((side, side * 3 / 4), (shown.Width, shown.Height));
            }
        }
    }

    [Fact]
    public async Task Answers_carry_the_security_rules()
    {
        await _site.StartAsync();
        using var browser = _site.Open();
        var answer = await browser.GetAsync("/connexion");
        Assert.Contains("default-src 'none'", string.Join(' ', answer.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", string.Join(' ', answer.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
        Assert.False(answer.Headers.Contains("Server"));
        var page = await answer.Content.ReadAsStringAsync(None);
        Assert.DoesNotContain("<script", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("style=", page, StringComparison.OrdinalIgnoreCase);

        var opened = await browser.PostAsync("/connexion", "/connexion", ("name", "Zem"), ("password", TestSite.Password));
        var cookie = opened.Headers.GetValues("Set-Cookie").Single(text => text.StartsWith("__Host-session=", StringComparison.Ordinal));
        Assert.All(["secure", "httponly", "samesite=lax"], rule => Assert.Contains(rule, cookie, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_form_from_another_site_is_refused()
    {
        await _site.StartAsync();
        using var browser = _site.Open();
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.SendAsync("/connexion", ("name", "Zem"), ("password", TestSite.Password))).StatusCode);
        using var signedIn = await _site.SignInAsync("Zem");
        Assert.Equal(HttpStatusCode.BadRequest, (await signedIn.SendAsync("/deconnexion")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await signedIn.GetAsync("/")).StatusCode);
    }

    [Theory]
    [InlineData("https://exemple.test/")]
    [InlineData("//exemple.test")]
    [InlineData("/\\exemple.test")]
    public async Task Signing_in_never_leads_to_another_site(string address)
    {
        await _site.StartAsync();
        using var browser = _site.Open();
        var answer = await browser.PostAsync("/connexion", "/connexion", ("name", "Zem"), ("password", TestSite.Password), ("retour", address));
        Assert.Equal("/", answer.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Too_many_attempts_are_slowed_down()
    {
        await _site.StartAsync();
        using var browser = _site.Open();
        var answers = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 11; attempt++)
        {
            answers.Add((await browser.PostAsync("/connexion", "/connexion", ("name", "Inconnu"), ("password", "mauvais"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
        Assert.All(answers[..^1], answer => Assert.Equal(HttpStatusCode.Redirect, answer));
    }

    [Fact]
    public async Task A_closed_account_leaves_at_once()
    {
        await _site.StartAsync();
        using var browser = await _site.SignInAsync("Visiteur");
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).StatusCode);
        var visitor = (await _site.Accounts.ListAsync(None)).Single(account => account.Name == "Visiteur");
        Assert.Null(await _site.Accounts.SetDisabledAsync(visitor.Id, true, None));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task A_temporary_password_is_replaced_first()
    {
        await _site.StartAsync();
        Assert.Null(await _site.Accounts.AddAsync("Nouveau", AccountRole.Consultation, TestSite.Password, isTemporary: true, None));
        using var browser = await _site.SignInAsync("Nouveau");
        Assert.Equal("/mot-de-passe", (await browser.GetAsync("/machines")).Headers.Location!.OriginalString);
        const string Page = "/mot-de-passe";
        var wrong = await browser.PostAsync(Page, Page, ("current", "faux"), ("password", "disquette-verte-17"), ("again", "disquette-verte-17"));
        Assert.Contains("Le mot de passe actuel est faux.", await browser.ReadAsync(wrong.Headers.Location!.OriginalString), StringComparison.Ordinal);
        var done = await browser.PostAsync(Page, Page, ("current", TestSite.Password), ("password", "disquette-verte-17"), ("again", "disquette-verte-17"));
        Assert.Equal("/", done.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/machines")).StatusCode);
    }

    [Fact]
    public async Task The_list_view_is_kept_sorted_and_has_chosen_columns()
    {
        await _site.StartAsync();
        foreach (var (name, year, rarity) in new[] { ("Amiga 500", 1987, Rarity.No), ("ZX81", 1981, Rarity.VeryRare), ("MO5", 1984, Rarity.Unobtainable) })
        {
            await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = name, Year = year, Processor = $"Puce {year}", Rarity = rarity });
        }

        using var browser = await _site.SignInAsync("Zem");
        Assert.DoesNotContain("<table", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
        var kept = await browser.PostAsync("/machines", "/affichage", ("vue", "liste"), ("retour", "/machines?mots=5"));
        Assert.Equal("/machines?mots=5", kept.Headers.Location!.OriginalString);
        async Task<string[]> NamesAsync(string address) =>
            [.. new AngleSharp.Html.Parser.HtmlParser().ParseDocument(await browser.ReadAsync(address)).QuerySelectorAll("tbody th").Select(cell => cell.TextContent)];
        Assert.Equal(["Amiga 500", "MO5"], await NamesAsync("/machines?mots=5"));
        Assert.Equal(["ZX81", "MO5", "Amiga 500"], await NamesAsync("/machines?tri=Year"));
        Assert.Equal(["Amiga 500", "MO5", "ZX81"], await NamesAsync("/machines?tri=-Year"));
        Assert.Equal(3, (await NamesAsync("/machines?tri=nimporte")).Length);

        Assert.DoesNotContain("Puce", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
        await browser.PostAsync("/machines", "/affichage", ("genre", "Machine"), ("colonnes", "Processor"), ("colonnes", "inconnue"));
        Assert.Contains("Puce 1984", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
        await browser.PostAsync("/machines", "/affichage", ("genre", "Machine"), ("colonnes", "Rarity"));
        Assert.Contains("Très rare", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
        Assert.Equal(["MO5", "ZX81", "Amiga 500"], await NamesAsync("/machines?tri=-Rarity"));
        await browser.PostAsync("/machines", "/affichage", ("genre", "Machine"), ("defaut", "1"));
        Assert.DoesNotContain("Puce", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
        await browser.PostAsync("/machines", "/affichage", ("vue", "fiches"));
        Assert.DoesNotContain("<table", await browser.ReadAsync("/machines"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_list_view_shows_the_main_photo_first_when_chosen()
    {
        await _site.StartAsync();
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "ZX81" });
        var main = new AttachmentDraft(Guid.CreateVersion7(), AttachmentKind.Photo, "face.png", true, null, Source("face.png", Picture()));
        var other = new AttachmentDraft(Guid.CreateVersion7(), AttachmentKind.Photo, "dos.png", false, null, Source("dos.png", Picture()));
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500", Attachments = [other, main] });

        using var browser = await _site.SignInAsync("Visiteur");

        // Chaque vignette s'agrandit, dans les fiches comme dans la liste.
        foreach (var page in new[] { "/machines", $"/fiche/{id}" })
        {
            Assert.Contains($"popovertarget=\"photo-{main.Id}\"", await browser.ReadAsync(page), StringComparison.Ordinal);
        }

        await browser.PostAsync("/machines", "/affichage", ("vue", "liste"));
        Assert.DoesNotContain("<img", await TableAsync(), StringComparison.Ordinal);

        await browser.PostAsync("/machines", "/affichage", ("genre", "Machine"), ("colonnes", "Photo"), ("colonnes", "Processor"));
        var table = await TableAsync();
        // La vignette, et la même photo en grand, montrée au clic.
        Assert.Equal(2, table.Split("<img").Length - 1);
        Assert.Contains($"popovertarget=\"photo-{main.Id}\"", table, StringComparison.Ordinal);
        Assert.Contains($"<img src=\"/fiche/{id}/photo/{main.Id}\" alt=\"Amiga 500\"", table, StringComparison.Ordinal);
        Assert.Contains($"/fiche/{id}/photo/{main.Id}?mini=true", table, StringComparison.Ordinal);
        Assert.True(table.IndexOf("class=\"photo\"", StringComparison.Ordinal) < table.IndexOf("tri=-Name", StringComparison.Ordinal));
        Assert.Contains("tri=Processor", table, StringComparison.Ordinal);
        Assert.DoesNotContain("tri=Photo", table, StringComparison.Ordinal);

        await browser.PostAsync("/machines", "/affichage", ("genre", "Machine"), ("defaut", "1"));
        Assert.DoesNotContain("<img", await TableAsync(), StringComparison.Ordinal);

        async Task<string> TableAsync() =>
            new AngleSharp.Html.Parser.HtmlParser().ParseDocument(await browser.ReadAsync("/machines")).QuerySelector("table")!.OuterHtml;
    }

    [Fact]
    public async Task A_visitor_never_sees_or_finds_personal_data()
    {
        await _site.StartAsync();
        var photo = new AttachmentDraft(Guid.NewGuid(), AttachmentKind.Photo, "SECRET-photo.png", true, "SECRET légende", Source("SECRET-photo.png", Picture()));
        var invoice = new AttachmentDraft(Guid.NewGuid(), AttachmentKind.Document, "SECRET-facture.png", false, null, Source("SECRET-facture.png", Picture()));
        var id = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Commodore 64",
            Processor = "MOS 6510",
            Location = "SECRET cave",
            Seller = "SECRET vendeur",
            SerialNumber = "SECRET-123",
            Owner = "SECRET propriétaire",
            Notes = "SECRET note",
            PurchasePrice = 4242,
            PurchaseCurrency = "CHF",
            Working = WorkingState.NotWorking,
            Faults = [new(new DateOnly(2026, 1, 2), "SECRET panne", null, null, false)],
            Loans = [new LoanDraft { Borrower = "SECRET musée", LentOn = new DateOnly(2026, 2, 3) }],
            Accessories = [new("Alimentation", 1, true, null, "SECRET remarque")],
            Attachments = [photo, invoice],
        });

        using var visitor = await _site.SignInAsync("Visiteur");
        var pages = await visitor.ReadAsync("/machines") + await visitor.ReadAsync($"/fiche/{id}");
        Assert.Contains("MOS 6510", pages, StringComparison.Ordinal);
        Assert.Contains("Alimentation", pages, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", pages, StringComparison.Ordinal);
        Assert.DoesNotContain("4242", pages, StringComparison.Ordinal);

        // Même en demandant ces colonnes, la vue Liste ne montre rien de plus.
        await visitor.PostAsync("/machines", "/affichage", ("vue", "liste"), ("retour", "/machines"));
        await visitor.PostAsync("/machines", "/affichage", ("genre", "Machine"), ("colonnes", "Processor"), ("colonnes", "Seller"), ("colonnes", "Owner"), ("colonnes", "PurchasePrice"), ("colonnes", "SerialNumber"));
        var table = await visitor.ReadAsync("/machines?tri=-Seller");
        Assert.Contains("MOS 6510", table, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", table, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"Seller\"", table, StringComparison.Ordinal);
        Assert.DoesNotContain("4242", table, StringComparison.Ordinal);
        Assert.Contains("Aucune fiche ne correspond.", await visitor.ReadAsync("/machines?mots=vendeur"), StringComparison.Ordinal);
        Assert.Equal("image/jpeg", (await visitor.GetAsync($"/fiche/{id}/photo/{photo.Id}?mini=true")).Content.Headers.ContentType!.MediaType);

        // Un fichier ne contient pas plus que les pages.
        var files = await visitor.ReadAsync("/exporter/machines?fichier=Csv") + await visitor.ReadAsync("/exporter/machines?fichier=Html&colonnes=liste&tri=-Seller")
            + await visitor.ReadAsync($"/fiche/{id}/exporter?fichier=Html") + await visitor.ReadAsync($"/fiche/{id}/exporter?fichier=Text");
        Assert.Contains("MOS 6510", files, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", files, StringComparison.Ordinal);
        Assert.DoesNotContain("4242", files, StringComparison.Ordinal);
        Assert.DoesNotContain("data:image", files, StringComparison.Ordinal);
        Assert.DoesNotContain("Commodore 64", await visitor.ReadAsync("/exporter/machines?fichier=Csv&lieu=SECRET%20cave"), StringComparison.Ordinal);

        var dashboard = await visitor.ReadAsync("/tableau-de-bord");
        Assert.Contains($"/fiche/{id}", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("Prix payé", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("Prêts", dashboard, StringComparison.Ordinal);

        using var owner = await _site.SignInAsync("Zem");
        dashboard = await owner.ReadAsync("/tableau-de-bord");
        Assert.Contains("SECRET musée", dashboard, StringComparison.Ordinal);
        Assert.Contains("SECRET panne", dashboard, StringComparison.Ordinal);
        Assert.Contains("242 CHF", dashboard, StringComparison.Ordinal);
        Assert.Contains("SECRET vendeur", await owner.ReadAsync($"/fiche/{id}/exporter?fichier=Text"), StringComparison.Ordinal);
        Assert.Contains("SECRET propriétaire", await owner.ReadAsync("/exporter/machines?fichier=Csv"), StringComparison.Ordinal);
        var reduced = await owner.ReadAsync("/exporter/machines?fichier=Csv&lieu=SECRET%20cave&sans-personnel=true")
            + await owner.ReadAsync($"/fiche/{id}/exporter?fichier=Html&sans-personnel=true");
        Assert.Contains("Commodore 64", reduced, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", reduced, StringComparison.Ordinal);
        Assert.Contains("SECRET vendeur", await owner.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
        Assert.Contains("Commodore 64", await owner.ReadAsync("/machines?mots=vendeur"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/fiche/{id}/photo/{invoice.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_query_works_in_each_language_and_in_an_export()
    {
        await _site.StartAsync();
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "HB-75", Family = "MSX", Year = 1984, Location = "SECRET cave" });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "VG-8235", Family = "MSX", Year = 1986, PurchasePrice = 50, PurchaseCurrency = "CHF" });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500", Family = "Amiga", Year = 1987 });
        using var owner = await _site.SignInAsync("Zem");
        owner.Speak("fr");
        async Task<string> AskAsync(Browser browser, string text) =>
            (await browser.PostAsync("/machines", "/recherche", ("page", "/machines"), ("mots", text), ("avec", "ia"))).Headers.Location!.OriginalString;

        var address = await AskAsync(owner, "? machine:MSX tri:année-");
        Assert.Equal("/machines?requete=machine:MSX sort:year-", Uri.UnescapeDataString(address));
        var page = await owner.ReadAsync(address);
        Assert.Contains("value=\"? machine:MSX tri:année-\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>Amiga 500</strong>", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("<strong>VG-8235", StringComparison.Ordinal) < page.IndexOf("<strong>HB-75", StringComparison.Ordinal));
        using var english = await _site.SignInAsync("Zem");
        english.Speak("en");
        Assert.Contains("value=\"? machine:MSX sort:year-\"", await english.ReadAsync(address), StringComparison.Ordinal);

        // Le fichier suit la requête et son ordre.
        var file = await owner.ReadAsync(address.Replace("/machines", "/exporter/machines", StringComparison.Ordinal) + "&fichier=Csv");
        Assert.DoesNotContain("Amiga", file, StringComparison.Ordinal);
        Assert.True(file.IndexOf("VG-8235", StringComparison.Ordinal) < file.IndexOf("HB-75", StringComparison.Ordinal));

        // Une requête refusée reste dans le champ, et ne montre ni n'exporte rien.
        var refused = await AskAsync(owner, "? machin:<b>");
        page = await owner.ReadAsync(refused);
        Assert.Contains("« machin » n’est pas un champ", page, StringComparison.Ordinal);
        Assert.Contains("? machin:<b>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/exporter/machines?fichier=Csv&requete=machin")).StatusCode);
        Assert.Contains("trop longue", await owner.ReadAsync(await AskAsync(owner, "?" + new string('a', 3000))), StringComparison.Ordinal);

        // Un compte qui ne voit pas les données personnelles ne peut pas les deviner.
        using var visitor = await _site.SignInAsync("Visiteur");
        visitor.Speak("fr");
        page = await visitor.ReadAsync(await AskAsync(visitor, "? emplacement:secret"));
        Assert.Contains("données personnelles", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<code>emplacement", page, StringComparison.Ordinal);
        Assert.Contains("<strong>HB-75", await visitor.ReadAsync(await AskAsync(visitor, "? machine:msx et année<1985")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Queries_are_kept_by_an_editor_and_used_by_all()
    {
        await _site.StartAsync();
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "HB-75", Family = "MSX" });
        using var owner = await _site.SignInAsync("Zem");
        owner.Speak("fr");
        const string Shown = "/machines?requete=machine:MSX";
        async Task<string> KeepAsync(string name, string query) => await owner.ReadAsync((await owner.PostAsync(
            Shown, "/requetes", ("page", "/machines"), ("requete", query), ("nom", name))).Headers.Location!.OriginalString);

        Assert.Contains("La requête « Mes <b>MSX</b> » est enregistrée.", WebUtility.HtmlDecode(await KeepAsync("Mes <b>MSX</b>", "? machine:MSX et pas prix")), StringComparison.Ordinal);
        await KeepAsync("SECRET", "? emplacement:cave");
        var page = await KeepAsync("Tous les MSX", "? machine:MSX");
        Assert.Contains("SECRET", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync(Shown, "/requetes", ("page", "/machines"), ("requete", "? machin"), ("nom", "Faux"))).StatusCode);

        // Un compte sans droit de modification s'en sert, sans voir celles qui citent une donnée personnelle.
        using var visitor = await _site.SignInAsync("Visiteur");
        page = await visitor.ReadAsync("/machines");
        Assert.Contains("Tous les MSX", page, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", page, StringComparison.Ordinal);
        Assert.DoesNotContain("MSX</b>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("/supprimer", page, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.BadRequest, (await visitor.PostAsync("/machines", "/requetes", ("page", "/machines"), ("requete", "? photo"), ("nom", "Intrus"))).StatusCode);

        var queries = _site.Get<ISavedQueries>();
        var kept = await queries.ListAsync(None);
        Assert.Equal(["Mes <b>MSX</b>", "SECRET", "Tous les MSX"], kept.Select(entry => entry.Name));
        await visitor.PostAsync("/machines", $"/requetes/{kept[2].Id}/supprimer", ("retour", "/machines"));
        Assert.Equal(3, (await queries.ListAsync(None)).Count);
        await owner.PostAsync(Shown, $"/requetes/{kept[2].Id}/supprimer", ("retour", Shown));
        Assert.Equal(2, (await queries.ListAsync(None)).Count);
    }

    [Fact]
    public async Task A_personal_record_does_not_exist_for_a_visitor()
    {
        await _site.StartAsync();
        var photo = new AttachmentDraft(Guid.NewGuid(), AttachmentKind.Photo, "photo.png", true, null, Source("photo.png", Picture()));
        var id = await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine, Name = "SECRET machine", IsPersonal = true, Working = WorkingState.NotWorking, Attachments = [photo],
        });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500" });
        const string Labels = "/etiquettes?fichier=OpenDocument&planche=L7160&premiere=1&adresse=https%3A%2F%2Fmon-mac.local";

        using var visitor = await _site.SignInAsync("Visiteur");
        var pages = await visitor.ReadAsync("/machines") + await visitor.ReadAsync("/tableau-de-bord") + await visitor.ReadAsync("/exporter/machines?fichier=Csv&fiches-personnelles=true");
        await visitor.PostAsync("/machines", "/affichage", ("vue", "liste"));
        pages += await visitor.ReadAsync("/machines");
        Assert.Contains("Amiga 500", pages, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", pages, StringComparison.Ordinal);
        Assert.DoesNotContain("ersonnelle", pages, StringComparison.Ordinal);
        foreach (var path in new[] { string.Empty, $"/photo/{photo.Id}", "/exporter?fichier=Html", Labels })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/fiche/{id}{path}")).StatusCode);
        }

        using var owner = await _site.SignInAsync("Zem");
        Assert.Contains("Fiches personnelles parmi elles : 1.", await owner.ReadAsync("/machines"), StringComparison.Ordinal);
        Assert.Equal("image/jpeg", (await owner.GetAsync($"/fiche/{id}/photo/{photo.Id}")).Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain("SECRET", await owner.ReadAsync("/exporter/machines?fichier=Csv"), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", await owner.ReadAsync("/exporter/machines?fichier=Csv&fiches-personnelles=true&sans-personnel=true"), StringComparison.Ordinal);
        Assert.Contains("SECRET", await owner.ReadAsync("/exporter/machines?fichier=Csv&fiches-personnelles=true"), StringComparison.Ordinal);
        Assert.Contains("SECRET", await owner.ReadAsync($"/fiche/{id}/exporter?fichier=Text"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"/fiche/{id}/exporter?fichier=Text&sans-personnel=true")).StatusCode);

        async Task<string> ReadLabelsAsync(string path)
        {
            using var archive = new System.IO.Compression.ZipArchive(await (await owner.GetAsync(path)).Content.ReadAsStreamAsync(None));
            using var document = new StreamReader(archive.GetEntry("content.xml")!.Open());
            return await document.ReadToEndAsync(None);
        }

        var labels = await ReadLabelsAsync(Labels.Replace("/etiquettes", "/etiquettes/machines", StringComparison.Ordinal));
        Assert.Contains("Amiga 500", labels, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", labels, StringComparison.Ordinal);
        Assert.Contains("SECRET", await ReadLabelsAsync($"/fiche/{id}{Labels}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Labels_lead_to_the_records()
    {
        await _site.StartAsync();
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500", Notes = "SECRET" });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Commodore 64" });
        using var visitor = await _site.SignInAsync("Visiteur");
        Assert.Contains($"/fiche/{id}/etiquettes", await visitor.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"https://127.0.0.1", await visitor.ReadAsync("/machines"), StringComparison.Ordinal);

        async Task<string> ReadLabelsAsync(string path)
        {
            var answer = await visitor.GetAsync($"{path}fichier=Word&planche=L7160&premiere=1&adresse=https%3A%2F%2Fmon-mac.local%3A8443");
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            using var archive = new System.IO.Compression.ZipArchive(await answer.Content.ReadAsStreamAsync(None));
            using var document = new StreamReader(archive.GetEntry("word/document.xml")!.Open());
            return await document.ReadToEndAsync(None);
        }

        var one = await ReadLabelsAsync($"/fiche/{id}/etiquettes?");
        Assert.Contains($"https://mon-mac.local:8443/fiche/{id}", one, StringComparison.Ordinal);
        Assert.DoesNotContain("Commodore 64", one, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", one, StringComparison.Ordinal);
        Assert.Contains("Commodore 64", await ReadLabelsAsync("/etiquettes/machines?"), StringComparison.Ordinal);
        Assert.DoesNotContain("Commodore 64", await ReadLabelsAsync("/etiquettes/machines?mots=amiga&"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.GetAsync("/etiquettes/machines?fichier=Word&planche=L7160&premiere=1&adresse=javascript:alert(1)")).StatusCode);
    }

    [Fact]
    public async Task The_shown_records_are_downloaded_in_every_format()
    {
        await _site.StartAsync();
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Essai 1/2", Year = 1984, Processor = "Z80" });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Essai final", Year = 1987 });
        await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Autre", Year = 1990 });
        using var browser = await _site.SignInAsync("Zem");
        await browser.PostAsync("/machines", "/affichage", ("vue", "liste"));
        Assert.Contains("name=\"depuis\" value=\"1984\"", await browser.ReadAsync("/machines?mots=essai&depuis=1984&tri=-Year"), StringComparison.Ordinal);

        var csv = await browser.ReadAsync("/exporter/machines?fichier=Csv&mots=essai&depuis=1984&tri=-Year&colonnes=liste");
        Assert.True(csv.IndexOf("Essai final", StringComparison.Ordinal) < csv.IndexOf("Essai 1/2", StringComparison.Ordinal));
        Assert.DoesNotContain("Autre", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("Z80", csv, StringComparison.Ordinal);
        Assert.Contains("Z80", await browser.ReadAsync("/exporter/machines?fichier=Csv&mots=essai"), StringComparison.Ordinal);

        foreach (var (format, start) in new[] { ("Excel", "PK"), ("OpenDocument", "PK"), ("Pdf", "%PDF"), ("Html", "<!") })
        {
            var answer = await browser.GetAsync($"/fiche/{id}/exporter?fichier={format}");
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Equal("attachment", answer.Content.Headers.ContentDisposition!.DispositionType);
            Assert.StartsWith("Essai 1_2.", answer.Content.Headers.ContentDisposition.FileNameStar, StringComparison.Ordinal);
            Assert.StartsWith(start, System.Text.Encoding.Latin1.GetString(await answer.Content.ReadAsByteArrayAsync(None)), StringComparison.Ordinal);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync("/exporter/machines?fichier=Pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync("/exporter/machines?fichier=99")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/fiche/{Guid.NewGuid()}/exporter?fichier=Pdf")).StatusCode);
    }

    [Fact]
    public async Task Text_from_a_record_is_never_run()
    {
        await _site.StartAsync();
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Software, Name = "<script>alert(1)</script>" });
        using var browser = await _site.SignInAsync("Zem");
        foreach (var path in new[] { "/logiciels", $"/fiche/{id}" })
        {
            Assert.DoesNotContain("<script", await (await browser.GetAsync(path)).Content.ReadAsStringAsync(None), StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/fiche/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task An_administrator_manages_the_accounts()
    {
        await _site.StartAsync();
        using var visitor = await _site.SignInAsync("Visiteur");
        Assert.DoesNotContain("/comptes", await visitor.ReadAsync("/"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await visitor.GetAsync("/comptes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await visitor.PostAsync("/", "/comptes", ("_handler", "nouveau"), ("nom", "Pirate"), ("role", "Administration"))).StatusCode);

        using var browser = await _site.SignInAsync("Zem");
        async Task<string> SendAsync(string handler, params (string Name, string Value)[] fields)
        {
            var answer = await browser.PostAsync("/comptes", "/comptes", [("_handler", handler), .. fields]);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            return WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync(None));
        }

        async Task<Account?> FindAsync(string name) => (await _site.Accounts.ListAsync(None)).FirstOrDefault(account => account.Name == name);
        var page = await SendAsync("nouveau", ("nom", "Lina"), ("role", "Consultation"));
        var password = Regex.Match(page, "[A-Za-z2-9]{4}(-[A-Za-z2-9]{4}){3}").Value;
        Assert.Equal(SignInOutcome.Success, (await _site.Accounts.SignInAsync("Lina", password, None)).Outcome);
        Assert.True((await FindAsync("Lina"))!.MustChangePassword);
        Assert.DoesNotContain(password, await browser.ReadAsync("/comptes"), StringComparison.Ordinal);
        Assert.Contains("role=\"alert\"", await SendAsync("nouveau", ("nom", "lina"), ("role", "Consultation")), StringComparison.Ordinal);

        var id = (await FindAsync("Visiteur"))!.Id.ToString();
        await SendAsync($"compte-{id}", ("id", id), ("geste", "donnees"));
        Assert.True((await FindAsync("Visiteur"))!.ShowsPersonalData);
        await SendAsync($"compte-{id}", ("id", id), ("geste", "role"), ("role", "Administration"));
        Assert.True((await FindAsync("Visiteur"))!.IsAdministrator);
        Assert.Equal(HttpStatusCode.Redirect, (await visitor.GetAsync("/")).StatusCode);
        await SendAsync($"compte-{id}", ("id", id), ("geste", "supprimer"));
        Assert.Null(await FindAsync("Visiteur"));

        // Une demande fabriquée ne peut pas fermer sa propre connexion.
        var mine = (await FindAsync("Zem"))!.Id.ToString();
        await SendAsync($"compte-{mine}", ("id", mine), ("geste", "supprimer"));
        Assert.NotNull(await FindAsync("Zem"));
    }

    [Fact]
    public async Task Each_right_opens_only_its_own_pages()
    {
        await _site.StartAsync();
        _site.ChooseModel();
        var id = await AddAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Amiga 500", Notes = "secret" });
        await _site.Accounts.SaveRoleAsync(null, "Essai", AccountRights.None, None);
        var role = (await _site.Accounts.ListRolesAsync(None)).Single(entry => entry.Label == "Essai");
        await _site.Accounts.AddAsync("Lina", role, TestSite.Password, false, None);
        using var browser = await _site.SignInAsync("Lina");

        async Task<bool> OpensAsync(string path) => (await browser.GetAsync(path)).StatusCode != HttpStatusCode.Forbidden;
        async Task<bool> SendsAsync(string path) => (await browser.PostAsync("/", path)).StatusCode != HttpStatusCode.Forbidden;
        foreach (var right in AccountRole.Choices.Prepend(AccountRights.None))
        {
            // La même connexion reste ouverte : le changement agit tout de suite.
            Assert.Null(await _site.Accounts.SaveRoleAsync(role.Id, "Essai", right, None));
            var rights = AccountRole.Complete(right);
            Assert.Equal(rights.HasFlag(AccountRights.Edit), await OpensAsync($"/fiche/{id}/modifier"));
            Assert.Equal(rights.HasFlag(AccountRights.Edit), (await browser.SendPhotoAsync("/mot-de-passe", $"/fiche/{id}/photos", "a.txt", [1])).StatusCode != HttpStatusCode.Forbidden);
            Assert.Equal(rights.HasFlag(AccountRights.Export), await OpensAsync("/exporter/machines?fichier=csv"));
            Assert.Equal(rights.HasFlag(AccountRights.Export), await OpensAsync($"/fiche/{id}/exporter?fichier=csv"));
            Assert.Equal(rights.HasFlag(AccountRights.TalkToAi), await OpensAsync($"/fiche/{id}/discussion"));
            Assert.False(await OpensAsync("/comptes") || await OpensAsync("/roles"));
            Assert.False(await SendsAsync("/roles"));

            var record = await browser.ReadAsync($"/fiche/{id}");
            Assert.Equal(rights.HasFlag(AccountRights.PersonalData), record.Contains("secret", StringComparison.Ordinal));
            Assert.Equal(rights.HasFlag(AccountRights.Edit), record.Contains("/modifier", StringComparison.Ordinal));
            Assert.Equal(rights.HasFlag(AccountRights.Export), record.Contains("/exporter", StringComparison.Ordinal));
            Assert.Equal(rights.HasFlag(AccountRights.TalkToAi), record.Contains("/discussion", StringComparison.Ordinal));
            Assert.Equal(rights.HasFlag(AccountRights.SearchWithAi), (await browser.ReadAsync("/")).Contains("value=\"ia\"", StringComparison.Ordinal));
            if (rights.HasFlag(AccountRights.Edit))
            {
                var form = await browser.ReadAsync($"/fiche/{id}/modifier");
                Assert.Equal(rights.HasFlag(AccountRights.Fill), form.Contains("name=\"remplir\"", StringComparison.Ordinal));
                Assert.Equal(rights.HasFlag(AccountRights.Delete), form.Contains("/supprimer", StringComparison.Ordinal));
            }

            if (!rights.HasFlag(AccountRights.Delete))
            {
                Assert.False(await SendsAsync($"/fiche/{id}/supprimer"));
            }
        }

        Assert.NotNull(await _site.Get<IHardwareService>().GetAsync(id, None));
    }

    [Fact]
    public async Task A_downloaded_list_contains_the_main_photo_on_request()
    {
        await _site.StartAsync();
        await AddAsync(new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Amiga 500",
            Attachments = [new(Guid.CreateVersion7(), AttachmentKind.Photo, "a.png", true, null, Source("a.png", Picture()))],
        });
        using var visitor = await _site.SignInAsync("Visiteur");
        Assert.Contains("name=\"photos\"", await visitor.ReadAsync("/"), StringComparison.Ordinal);
        Assert.Contains("data:image/jpeg", await visitor.ReadAsync("/exporter/machines?fichier=Html&photos=true"), StringComparison.Ordinal);
        Assert.DoesNotContain("data:image/jpeg", await visitor.ReadAsync("/exporter/machines?fichier=Html"), StringComparison.Ordinal);
        Assert.DoesNotContain("Photo", await visitor.ReadAsync("/exporter/machines?fichier=Csv&photos=true"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_administrator_manages_the_roles()
    {
        await _site.StartAsync();
        using var browser = await _site.SignInAsync("Zem");
        async Task<string> SendAsync(string handler, params (string Name, string Value)[] fields)
        {
            var answer = await browser.PostAsync("/roles", "/roles", [("_handler", handler), .. fields]);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            return WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync(None));
        }

        async Task<AccountRole?> FindAsync(string name) => (await _site.Accounts.ListRolesAsync(None)).FirstOrDefault(role => role.Label == name);
        Assert.Contains("role=\"status\"", await SendAsync("nouveau", ("nom", "Aide"), ("droits", "Edit"), ("droits", "Export")), StringComparison.Ordinal);
        var role = (await FindAsync("Aide"))!;
        Assert.Equal(AccountRights.Edit | AccountRights.PersonalData | AccountRights.Export, role.Rights);
        Assert.Contains($"value=\"{role.Id}\"", await browser.ReadAsync("/comptes"), StringComparison.Ordinal);

        await SendAsync($"role-{role.Key}", ("id", role.Id.ToString()), ("geste", "enregistrer"), ("nom", "Amis"));
        Assert.Equal(AccountRights.None, (await FindAsync("Amis"))!.Rights);
        await SendAsync($"role-{role.Key}", ("id", role.Id.ToString()), ("geste", "supprimer"));
        Assert.Null(await FindAsync("Amis"));

        // Une demande fabriquée ne peut pas changer Administration.
        var other = AccountRole.Consultation;
        Assert.Contains("role=\"alert\"",
            await SendAsync($"role-{other.Key}", ("id", AccountRole.Administration.Id.ToString()), ("geste", "enregistrer"), ("nom", "Chef")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_browser_has_its_language()
    {
        await _site.StartAsync();
        using var browser = _site.Open();
        browser.Speak("en-GB");
        Assert.Contains("lang=\"en\"", await browser.ReadAsync("/connexion"), StringComparison.Ordinal);
        await browser.PostAsync("/connexion", "/langue", ("language", "fr"), ("retour", "/connexion"));
        Assert.Contains("Se connecter", await browser.ReadAsync("/connexion"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_certificate_is_private_and_kept()
    {
        await _site.StartAsync();
        var store = _site.Get<CertificateStore>();
        using var first = store.Load().Certificate;
        using var second = store.Load().Certificate;
        Assert.Equal(first.Thumbprint, second.Thumbprint);
        Assert.True(first.HasPrivateKey);
        Assert.InRange((first.NotAfter - first.NotBefore).TotalDays, 700, 825);
        Assert.True(first.MatchesHostname("localhost") && first.MatchesHostname("127.0.0.1"));
        if (!OperatingSystem.IsWindows())
        {
            var folder = _site.Get<ServerFolder>().Path;
            foreach (var file in Directory.GetFiles(folder))
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
            }
        }
    }

    [Theory]
    [InlineData("site.pfx", "secret")]
    [InlineData("site.pfx", null)]
    [InlineData("site.pem", "secret")]
    [InlineData("site.pem", null)]
    public async Task A_personal_certificate_is_served_with_its_authority(string file, string? password)
    {
        var manager = _site.Get<ICertificateManager>();
        var (path, thumbprint) = WriteCertificate(file, password, DateTimeOffset.UtcNow.AddDays(30));
        try
        {
            if (password is not null)
            {
                Assert.Equal(CertificateProblem.Unreadable, manager.Install(path, "faux"));
                Assert.Null(manager.Find());
            }

            Assert.Null(manager.Install(path, password));
        }
        finally
        {
            File.Delete(path);
        }

        Assert.Equal((true, "collection.example"), (manager.Find()!.IsPersonal, manager.Find()!.Name));
        Assert.Single(_site.Get<CertificateStore>().Load().Chain);
        await _site.StartAsync();
        string? served = null;
        using (var client = new TcpClient())
        {
            await client.ConnectAsync("localhost", _site.Server.Addresses[0].Port, None);
#pragma warning disable CA5359 // L'essai compare lui-même le certificat reçu.
            await using var stream = new SslStream(client.GetStream(), false, (_, certificate, _, _) =>
            {
                served = certificate!.GetCertHashString();
                return true;
            });
#pragma warning restore CA5359
            await stream.AuthenticateAsClientAsync("collection.example");
        }

        Assert.Equal(thumbprint, served);
        manager.RemovePersonal();
        Assert.False(manager.Find() is { IsPersonal: true });
    }

    [Fact]
    public void Unusable_certificates_are_refused()
    {
        var manager = _site.Get<ICertificateManager>();
        var (expired, _) = WriteCertificate("vieux.pfx", null, DateTimeOffset.UtcNow.AddDays(-1));
        var (keyless, _) = WriteCertificate("sans-cle.pem", null, DateTimeOffset.UtcNow.AddDays(30));
        File.WriteAllText(keyless, File.ReadAllText(keyless).Split("-----BEGIN PRIVATE KEY")[0]);
        var other = Path.GetTempFileName();
        File.WriteAllText(other, "pas un certificat");
        Assert.Equal(CertificateProblem.Expired, manager.Install(expired, null));
        Assert.Equal(CertificateProblem.NoPrivateKey, manager.Install(keyless, null));
        Assert.Equal(CertificateProblem.Unreadable, manager.Install(other, null));
        Assert.Equal(CertificateProblem.Unreadable, manager.Install(other + ".absent", null));
        Assert.Null(manager.Find());
        File.Delete(expired);
        File.Delete(keyless);
        File.Delete(other);
    }

    /// <summary>Certificat signé par une autorité d'essai, écrit avec elle et sa clé.</summary>
    private static (string Path, string Thumbprint) WriteCertificate(string file, string? password, DateTimeOffset end)
    {
        var start = DateTimeOffset.UtcNow.AddDays(-10);
        using var authorityKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var authorityRequest = new CertificateRequest("CN=Essai", authorityKey, HashAlgorithmName.SHA256);
        authorityRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var authority = authorityRequest.CreateSelfSigned(start, DateTimeOffset.UtcNow.AddDays(60));
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var bare = new CertificateRequest("CN=collection.example", key, HashAlgorithmName.SHA256).Create(authority, start, end, [1, 2, 3]);
        using var certificate = bare.CopyWithPrivateKey(key);
        using var authorityOnly = X509CertificateLoader.LoadCertificate(authority.RawData);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + file);
        if (Path.GetExtension(file) == ".pfx")
        {
            File.WriteAllBytes(path, new X509Certificate2Collection { authorityOnly, certificate }.Export(X509ContentType.Pfx, password)!);
        }
        else
        {
            var privateKey = password is null
                ? key.ExportPkcs8PrivateKeyPem()
                : key.ExportEncryptedPkcs8PrivateKeyPem(password, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000));
            File.WriteAllText(path, $"{certificate.ExportCertificatePem()}\n{authorityOnly.ExportCertificatePem()}\n{privateKey}\n");
        }

        return (path, certificate.Thumbprint);
    }

    [Fact]
    public async Task Commands_manage_the_accounts_and_the_server()
    {
        var commands = _site.Get<ServerCommands>();
        var terminal = new ScriptedTerminal(TestSite.Password, TestSite.Password);
        Assert.Equal(1, await commands.RunAsync(["server", "--port", "8444", "--local"], terminal, None));
        Assert.Equal(0, await commands.RunAsync(["user", "add", "Zem", "--role", "administration"], terminal, None));
        Assert.Equal(2, await commands.RunAsync(["serveur"], terminal, None));
        Assert.Equal(1, await commands.RunAsync(["user", "delete", "Zem"], terminal, None));
        Assert.Equal(2, await commands.RunAsync(["server", "--port", "0"], terminal, None));
        Assert.Equal(2, await commands.RunAsync(["user", "add", "Autre", "--role", "7"], terminal, None));
        Assert.DoesNotContain(terminal.Lines, line => line.Contains(TestSite.Password, StringComparison.Ordinal));

        using var stop = new CancellationTokenSource();
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        var running = commands.RunAsync(["server", "--local", "--port", $"{port}"], terminal, stop.Token);
        while (!_site.Server.IsRunning && !running.IsCompleted)
        {
            await Task.Delay(20, None);
        }

        Assert.Equal(port, _site.Server.Addresses[0].Port);
        await stop.CancelAsync();
        Assert.Equal(0, await running);
        Assert.False(_site.Server.IsRunning);
    }

    private static byte[] Picture()
    {
        using var bitmap = new SKBitmap(8, 8);
        using var content = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return content.ToArray();
    }

    private static AttachmentSource Source(string name, byte[] content) => new(name, () => Task.FromResult<Stream>(new MemoryStream(content)));

    private async Task<Guid> AddAsync(HardwareDraft draft) =>
        (await _site.Get<IHardwareService>().SaveAsync(draft, createMissingEntries: true, None)).Id!.Value;

    private sealed class ScriptedTerminal(params string[] secrets) : ITerminal
    {
        private readonly Queue<string> _secrets = new(secrets);

        public List<string> Lines { get; } = [];

        public void Write(string line) => Lines.Add(line);

        public void WriteError(string line) => Lines.Add(line);

        public string? ReadSecret(string label) => _secrets.TryDequeue(out var secret) ? secret : null;
    }
}
