using System.Net;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Web.Tests;

public sealed class SettingsTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly string[] Pages =
        ["/configuration", "/configuration/ia", "/configuration/choix", "/configuration/sauvegarde", "/configuration/journaux"];

    private readonly TestSite _site = new();

    private AppSettings Settings => _site.Get<AppSettings>();

    public async ValueTask InitializeAsync()
    {
        await _site.InitializeAsync();
        await _site.StartAsync();
    }

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task Only_an_administrator_opens_the_settings()
    {
        using var visitor = await _site.SignInAsync("Curieux");
        using var browser = await _site.SignInAsync("Zem");
        foreach (var page in Pages)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await visitor.GetAsync(page)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await visitor.PostAsync("/", page, ("_handler", "general"), ("internet", "oui"))).StatusCode);
            Assert.Contains("aria-current=\"page\"", await browser.ReadAsync(page), StringComparison.Ordinal);
        }

        Assert.False(Settings.AllowsInternet);
        Assert.DoesNotContain("/configuration", await visitor.ReadAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_administrator_changes_the_settings()
    {
        using var browser = await _site.SignInAsync("Zem");
        await SendAsync(browser, "/configuration", "general", ("langue", "en"), ("internet", "oui"));
        await SendAsync(browser, "/configuration", "serveur", ("port", "9443"), ("auto", "oui"));
        await SendAsync(browser, "/configuration", "serveur", ("port", "99999"));
        Assert.Equal((AppLanguage.English, true, 9443, true), (Settings.Language, Settings.AllowsInternet, Settings.ServerPort, Settings.StartsServer));
        Assert.False(Settings.KeepsAwake);
        await SendAsync(browser, "/configuration", "serveur", ("port", "9443"), ("eveil", "oui"));
        Assert.True(Settings.KeepsAwake);

        await SendAsync(browser, "/configuration/sauvegarde", "reglages", ("frequence", "Weekly"), ("versions", "3"), ("fichiers", "oui"));
        Assert.Equal((false, BackupFrequency.Weekly, 3, true), (Settings.BacksUp, Settings.BackupFrequency, Settings.BackupCount, Settings.BackupIncludesFiles));
        await SendAsync(browser, "/configuration/sauvegarde", "maintenant");
        Assert.NotNull(_site.Get<IAutomaticBackup>().FindLast());

        await SendAsync(browser, "/configuration/journaux", "reglages", ("acces", "oui"), ("niveau", "Debug"), ("mois", "3"));
        Assert.Equal((true, LogDetail.Debug, 3), (Settings.LogsAccess, Settings.LogDetail, Settings.JournalMonths));
    }

    [Fact]
    public async Task Each_visitor_can_choose_how_dates_are_written()
    {
        using var browser = await _site.SignInAsync("Zem");
        var id = (await _site.Get<IHardwareService>().SaveAsync(
            new HardwareDraft { Kind = HardwareKind.Machine, Name = "Datée", EnteredOn = new DateOnly(2019, 5, 6) }, true, None)).Id;
        await SendAsync(browser, "/configuration", "general", ("dates", "yyyy-MM-dd"));
        Assert.Equal("yyyy-MM-dd", Settings.DateFormat);
        using var visitor = await _site.SignInAsync("Curieux");
        Assert.Contains("2019-05-06", await visitor.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);

        var answer = await visitor.PostAsync(Site.PasswordPath, Site.DatesPath, ("format", "dd.MM.yyyy"));
        Assert.Equal((HttpStatusCode.Redirect, "__Host-dates=dd.MM.yyyy"), (answer.StatusCode, string.Join('|', answer.Headers.TryGetValues("Set-Cookie", out var kept) ? kept : []).Split(';')[0]));
        Assert.Contains("06.05.2019", await visitor.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
        Assert.Contains("2019-05-06", await browser.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
        await visitor.PostAsync(Site.PasswordPath, Site.DatesPath, ("format", "HH"));
        Assert.Contains("2019-05-06", await visitor.ReadAsync($"/fiche/{id}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_administrator_changes_and_restores_a_prompt()
    {
        using var browser = await _site.SignInAsync("Zem");
        var page = await SendAsync(browser, "/configuration/ia", "consigne-Answer", ("texte", "Réponds </textarea> vite."));
        Assert.Equal("Réponds </textarea> vite.", Settings.PromptOf(AiPrompt.Answer));
        Assert.Contains("Répondre à une question · Texte modifié", page, StringComparison.Ordinal);
        Assert.False(Settings.HasOwnPrompt(AiPrompt.Topic));
        Assert.Contains("Prompts de l’IA : Répondre à une question", await browser.ReadAsync("/configuration/journaux"), StringComparison.Ordinal);

        await SendAsync(browser, "/configuration/ia", "consigne-Answer", ("texte", "ignoré"), ("origine", "oui"));
        Assert.Equal(AiPrompts.DefaultOf(AiPrompt.Answer), Settings.PromptOf(AiPrompt.Answer));
    }

    [Fact]
    public async Task An_ai_model_is_chosen_with_its_server()
    {
        using var browser = await _site.SignInAsync("Zem");
        _site.Get<ModelLibrary>().LastPlacement = new ModelPlacement("essai.gguf", "RTX 3060", 18, 43);
        Assert.Contains("18 couches sur 43 avec RTX 3060", await browser.ReadAsync("/configuration/ia"), StringComparison.Ordinal);
        _site.Ai.Models = ["petit", "grand"];
        Assert.Contains("grand", await SendAsync(browser, "/configuration/ia", "serveur", ("serveur", AppSettings.OllamaAddress.AbsoluteUri)), StringComparison.Ordinal);
        Assert.Null(Settings.AiModel);
        await SendAsync(browser, "/configuration/ia", "modele", ("adresse", AppSettings.OllamaAddress.AbsoluteUri), ("modele", "grand"));
        Assert.Equal((AppSettings.OllamaAddress, "grand"), (Settings.AiAddress, Settings.AiModel));

        await SendAsync(browser, "/configuration/ia", "modele", ("adresse", "file:///etc/passwd"), ("modele", "petit"));
        await SendAsync(browser, "/configuration/ia", "modele", ("adresse", AppSettings.OllamaAddress.AbsoluteUri), ("modele", "absent"));
        Assert.Equal((AppSettings.OllamaAddress, "grand"), (Settings.AiAddress, Settings.AiModel));
    }

    [Fact]
    public async Task A_list_is_changed_from_the_browser()
    {
        using var browser = await _site.SignInAsync("Zem");
        var families = _site.Get<IReferenceListService<Family>>();
        const string Page = "/configuration/choix?liste=Family";
        async Task<ReferenceItem?> FindAsync(string name) => (await families.ListAsync(None)).FirstOrDefault(item => item.Name == name);

        await SendAsync(browser, Page, "ajouter", ("nom", "Thomson TO"));
        var added = await FindAsync("Thomson TO");
        Assert.Contains("class=\"problem\"", await SendAsync(browser, Page, "ajouter", ("nom", "Thomson TO")), StringComparison.Ordinal);

        var entry = $"{Page}&entree={added!.Id}";
        await SendAsync(browser, entry, "changer", ("geste", "renommer"), ("nom", "Thomson TO7"));
        Assert.Equal(added.Id, (await FindAsync("Thomson TO7"))!.Id);
        await SendAsync(browser, entry, "changer", ("geste", "supprimer"), ("nom", "Thomson TO7"));
        Assert.Null(await FindAsync("Thomson TO7"));
    }

    [Fact]
    public async Task The_journals_say_who_did_what()
    {
        var hardware = _site.Get<IHardwareService>();
        var id = (await hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "<b>HX-10</b>" }, true, None)).Id!.Value;
        using var browser = await _site.SignInAsync("Zem");
        await browser.GetAsync("/machines?mots=avant");
        Assert.Empty(_site.Get<IJournalFiles>().ReadLast(JournalKind.Access, 9));
        Settings.LogsAccess = true;
        Settings.LogDetail = LogDetail.Debug;
        await browser.GetAsync("/machines?mots=confidentiel");
        await browser.PostAsync($"/fiche/{id}/modifier", $"/fiche/{id}/supprimer");

        var deleted = _site.Get<IAuditLog>().Read(1)[0];
        Assert.Equal(
            (AuditOrigin.Browser, "Zem", "127.0.0.1", AuditAction.RecordDeleted, "<b>HX-10</b>"),
            (deleted.Origin, deleted.Account, deleted.Device, deleted.Action, deleted.Target));
        var raw = await (await browser.GetAsync("/configuration/journaux?compte=Zem")).Content.ReadAsStringAsync(None);
        Assert.Contains("&lt;b&gt;HX-10", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>HX-10", raw, StringComparison.Ordinal);

        var access = await browser.ReadAsync("/configuration/journaux?vue=acces");
        Assert.Contains("127.0.0.1 \"Zem\" \"GET /machines\" 200", access, StringComparison.Ordinal);
        var journals = _site.Get<IJournalFiles>();
        Assert.All(
            Enum.GetValues<JournalKind>().SelectMany(kind => journals.ReadLast(kind, 9999)),
            line => Assert.DoesNotContain("confidentiel", line, StringComparison.Ordinal));
    }

    private static async Task<string> SendAsync(Browser browser, string page, string handler, params (string Name, string Value)[] fields)
    {
        var answer = await browser.PostAsync(page, page, [("_handler", handler), .. fields]);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync(None));
    }
}
