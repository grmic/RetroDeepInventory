using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Accounts;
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
        .AddLogging().AddApplicationModule().AddSqliteDataModule().AddFilesModule(_folder).AddPdfModule().AddWebModule().BuildServiceProvider();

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
        foreach (var (name, role) in new[] { ("Zem", AccountRole.Administration), ("Visiteur", AccountRole.Consultation) })
        {
            Assert.Null(await Accounts.AddAsync(name, role, Password, isTemporary: false));
        }

        await Server.StartAsync(0, onlyThisComputer: true);
    }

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

    public void Speak(string language) => _client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
