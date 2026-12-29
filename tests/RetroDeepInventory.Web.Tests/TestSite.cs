using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Files;
using RetroDeepInventory.Pdf;

namespace RetroDeepInventory.Web.Tests;

/// <summary>Vrai serveur HTTPS et vraie base, dans un dossier temporaire.</summary>
public sealed class TestSite : IAsyncLifetime
{
    public const string Password = "cassette-bleue-42";
    private readonly string _folder = Directory.CreateTempSubdirectory("retrodeep-web-").FullName;
    private readonly ServiceProvider _services;

    public TestSite() => _services = new ServiceCollection()
        .AddLogging().AddApplicationModule().AddSqliteDataModule().AddFilesModule(_folder).AddPdfModule().AddWebModule()
        .AddSingleton<IAiEngine>(Ai).AddSingleton<IWebLookup>(Internet).AddSingleton<IWebSearch>(Search).AddSingleton<IModelSource, NoModelSource>().BuildServiceProvider();


    internal FakeAi Ai { get; } = new();

    internal FakeInternet Internet { get; } = new();

    internal FakeSearch Search { get; } = new();

    public IWebServer Server => Get<IWebServer>();

    public IAccountService Accounts => Get<IAccountService>();

    public T Get<T>()
        where T : notnull => _services.GetRequiredService<T>();

    public async ValueTask InitializeAsync() => await Get<IStorageInitializer>().InitializeAsync(CancellationToken.None);

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    public async Task StartAsync()
    {
        foreach (var (name, role) in new[] { ("Zem", AccountRole.Administration), ("Visiteur", AccountRole.Consultation), ("Curieux", AccountRole.ConsultationIa) })
        {
            Assert.Null(await Accounts.AddAsync(name, role, Password, isTemporary: false));
        }

        await Server.StartAsync(0, onlyThisComputer: true);
    }

    /// <summary>Choisit un modèle, comme dans Configuration.</summary>
    public void ChooseModel() => (Get<AppSettings>().AiAddress, Get<AppSettings>().AiModel) = (AppSettings.OllamaAddress, "essai");

    /// <summary>Un navigateur, avec ses propres cookies. Les redirections restent visibles.</summary>
    public Browser Open() => new(Server.Addresses[0]);

    public async Task<Browser> SignInAsync(string name)
    {
        var browser = Open();
        var answer = await browser.PostAsync("/connexion", "/connexion", ("name", name), ("password", Password));
        Assert.Equal((HttpStatusCode.Redirect, "/"), (answer.StatusCode, answer.Headers.Location?.OriginalString));
        return browser;
    }
}

public sealed partial class Browser(Uri address) : IDisposable
{
    private readonly HttpClient _client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        CookieContainer = new CookieContainer(),
#pragma warning disable CA5399, CA5400 // Certificat créé par le test, sur cet ordinateur.
        ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
#pragma warning restore CA5399, CA5400
    })
    { BaseAddress = address };

    public void Dispose() => _client.Dispose();

    public Task<HttpResponseMessage> GetAsync(string path) => _client.GetAsync(new Uri(path, UriKind.Relative));

    public async Task<string> ReadAsync(string path)
    {
        var answer = await GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync());
    }

    /// <summary>Remplit le formulaire d'une page, avec son jeton.</summary>
    public async Task<HttpResponseMessage> PostAsync(string page, string path, params (string Name, string Value)[] fields)
    {
        var token = Token().Match(await (await GetAsync(page)).Content.ReadAsStringAsync()).Groups[1].Value;
        return await SendAsync(path, [.. fields, ("__RequestVerificationToken", token)]);
    }

    public async Task<HttpResponseMessage> SendAsync(string path, params (string Name, string Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(fields.Select(field => KeyValuePair.Create(field.Name, field.Value)));
        return await _client.PostAsync(new Uri(path, UriKind.Relative), form);
    }

    /// <summary>Suit une demande longue jusqu'à la page qui en montre le résultat.</summary>
    public async Task<(string Address, string Page)> FollowAsync(HttpResponseMessage answer)
    {
        static string AddressIn(HttpResponseMessage message) => message.Headers.Location switch
        {
            { IsAbsoluteUri: true } full => full.PathAndQuery + full.Fragment,
            { } local => local.OriginalString,
            null => throw new InvalidOperationException($"Aucune redirection : {message.StatusCode}"),
        };

        var address = AddressIn(answer);
        for (var tries = 0; tries < 20; tries++)
        {
            var next = await GetAsync(address);
            if (next.StatusCode != HttpStatusCode.Redirect)
            {
                Assert.Equal(HttpStatusCode.OK, next.StatusCode);
                var page = WebUtility.HtmlDecode(await next.Content.ReadAsStringAsync());
                if (!address.StartsWith("/demande/", StringComparison.Ordinal))
                {
                    return (address, page);
                }

                continue;
            }

            address = AddressIn(next);
        }

        throw new TimeoutException(address);
    }

    /// <summary>Envoie un formulaire de la page comme le ferait un navigateur : toutes ses valeurs, puis les changements demandés.</summary>
    /// <param name="page">Page qui contient le formulaire.</param>
    /// <param name="html">Contenu de la page, ou vide pour l'ouvrir.</param>
    /// <param name="changes">Nouvelles valeurs. Une valeur vide décoche une case.</param>
    public async Task<HttpResponseMessage> SubmitAsync(string page, string? html = null, params (string Name, string? Value)[] changes)
    {
        html ??= await (await GetAsync(page)).Content.ReadAsStringAsync();
        var form = new HtmlParser().ParseDocument(html).QuerySelectorAll("main form").First(entry => entry.QuerySelector("[name=empreinte]") is not null);
        var values = new Dictionary<string, string>();
        foreach (var field in form.QuerySelectorAll("input, select, textarea"))
        {
            var name = field.GetAttribute("name")!;
            switch (field)
            {
                case IHtmlInputElement { Type: "checkbox" or "radio" } box when !box.IsChecked:
                    break;
                case IHtmlInputElement input:
                    values[name] = input.GetAttribute("value") ?? string.Empty;
                    break;
                case IHtmlSelectElement list:
                    values[name] = list.Value ?? string.Empty;
                    break;
                case IHtmlTextAreaElement area:
                    values[name] = area.Value.ReplaceLineEndings("\r\n");
                    break;
            }
        }

        foreach (var (name, value) in changes)
        {
            values[name] = value ?? string.Empty;
        }

        return await SendAsync(page, [.. values.Select(entry => (entry.Key, entry.Value))]);
    }

    public async Task<HttpResponseMessage> SendPhotoAsync(string page, string path, string fileName, byte[] content, string field = "photos")
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(Token().Match(await ReadRawAsync(page)).Groups[1].Value), "__RequestVerificationToken" },
            { new ByteArrayContent(content), field, fileName },
        };
        return await _client.PostAsync(new Uri(path, UriKind.Relative), form);
    }

    private async Task<string> ReadRawAsync(string page) => await (await GetAsync(page)).Content.ReadAsStringAsync();

    public void Speak(string language) => _client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
