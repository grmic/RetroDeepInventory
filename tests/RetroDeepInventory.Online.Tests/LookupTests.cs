using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Online.Tests;

public class LookupTests
{
    /// <summary>Même structure qu'un article réel : encadré, styles, références et texte caché.</summary>
    private const string Article = """
        <div class="mw-parser-output"><style>.infobox{float:right}</style>
        <table class="infobox hproduct"><caption>Canon V-20</caption><tbody>
        <tr><td colspan="2" class="infobox-image"><img src="//exemple.test/x.jpg"></td></tr>
        <tr><th scope="row" class="infobox-label">Release date</th><td class="infobox-data"><ul><li>EU: May 1984</li><li>JP: 1983<span style="display:none">(1970)</span></li></ul></td></tr>
        <tr><th scope="row" class="infobox-label"><a href="/x">CPU</a></th><td class="infobox-data"><a href="/z80">NEC 780C</a> @ 3.25&nbsp;MHz<sup class="reference">[1]</sup></td></tr>
        <tr><th scope="row" class="infobox-label">Memory</th><td class="infobox-data">64 KB<script>alert(1)</script></td></tr>
        <tr><th scope="row" class="infobox-label">Operating system</th><td class="infobox-data">MSX BASIC</td></tr>
        <tr><th scope="row" class="infobox-label">Display</th><td class="infobox-data">256 × 192</td></tr>
        <tr><th scope="row" class="infobox-label">Graphics</th><td class="infobox-data">TMS9918A</td></tr>
        </tbody></table>
        <p class="mw-empty-elt"></p><p>The <b>Canon V-20</b> was a MSX microcomputer. It is unlike an Atari.</p></div>
        """;

    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly AiServer Server = new(new Uri("http://localhost:1234/v1"), "qwen");

    private static readonly FactQuery Query = new(HardwareKind.Machine, "V-20", "Canon")
    {
        Choices = new Dictionary<FactField, IReadOnlyList<string>> { [FactField.Family] = ["Atari", "MSX"] },
    };

    private static readonly FactQuery PocketComputer = new(HardwareKind.Machine, "PB-300", "Casio")
    {
        Choices = new Dictionary<FactField, IReadOnlyList<string>> { [FactField.Family] = ["Casio", "MSX"], [FactField.Category] = ["Ordinateur de poche"] },
        Known = new Dictionary<FactField, string>
        {
            [FactField.Manufacturer] = "Casio",
            [FactField.Family] = "Casio",
            [FactField.Category] = "Ordinateur de poche",
        },
    };

    [Fact]
    public async Task Wikipedia_receives_only_the_name_and_gives_the_exact_article_first()
    {
        using var handler = new Handler(request => Search(request.RequestUri!.Host.StartsWith("en", StringComparison.Ordinal)
            ? ["Canon EOS", "Canon V-20 (computer)"]
            : ["Canon (artillerie)", "Canon V-20"]));
        using var services = Create(handler);

        var pages = await services.GetRequiredService<IWebLookup>().SearchAsync(Query, None);

        Assert.Equal(["Canon V-20 (computer)", "Canon EOS", "Canon (artillerie)"], pages.Where(page => page.Title != "Canon V-20").Select(page => page.Title));
        Assert.Equal("Canon V-20", pages[1].Title);
        Assert.Equal([true, true, false, false], pages.Select(page => page.IsLikely));
        Assert.Equal("https://en.wikipedia.org/wiki/Canon_V-20_(computer)", pages[0].Address.OriginalString.Replace("%28", "(", StringComparison.Ordinal).Replace("%29", ")", StringComparison.Ordinal));
        Assert.Equal(["en.wikipedia.org", "fr.wikipedia.org"], handler.Requests.Select(request => request.Address.Host));
        Assert.All(handler.Requests, request =>
        {
            Assert.Contains("srsearch=Canon%20V-20&", request.Address.Query, StringComparison.Ordinal);
            Assert.Equal("https", request.Address.Scheme);
        });
    }

    [Fact]
    public async Task A_typing_mistake_still_finds_the_article()
    {
        using var handler = new Handler(request => Search(!request.RequestUri!.Query.Contains('~', StringComparison.Ordinal) ? []
            : request.RequestUri.Host.StartsWith("en", StringComparison.Ordinal) ? ["Half-Life (series)", "Half-Life: Opposing Force"]
            : ["Half-Life"]));
        using var services = Create(handler);

        var pages = await services.GetRequiredService<IWebLookup>().SearchAsync(new FactQuery(HardwareKind.Software, "Halfe-Life Opposing Force", "Sierra"), None);

        Assert.Equal(["Half-Life: Opposing Force", "Half-Life (series)", "Half-Life"], pages.Select(page => page.Title));
        Assert.Equal([true, false, false], pages.Select(page => page.IsLikely));
        Assert.Equal(4, handler.Requests.Count);
        Assert.Contains("srsearch=Sierra~1%20Halfe~1%20Life~1%20Opposing~1%20Force~1&", handler.Requests[2].Address.Query, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Half-Life: Opposing Force", "Halfe-Life Opposing Force", true)]
    [InlineData("Day of the Tentacle", "Day of the Tentacel", true)]
    [InlineData("King's Quest V", "Kings Qest V", true)]
    [InlineData("Pokémon Stadium", "Pokemon Stadum", true)]
    [InlineData("Nemesis 2", "Nemessis 2", true)]
    [InlineData("Nemesis 3", "Nemessis 2", false)]
    [InlineData("Casio PB-3000", "Casio PB-300", false)]
    [InlineData("Final Fantasy VII", "Final Fantasy VI", false)]
    [InlineData("Final Fantasy VIII", "Final Fantasy XIII", false)]
    [InlineData("Half-Life", "Halfe-Life Opposing Force", false)]
    [InlineData("Quaker", "Quake", false)]
    public void A_near_name_keeps_its_numbers(string title, string name, bool expected)
    {
        Assert.Equal(expected, NearName.IsSame(title, name));
        Assert.Equal(expected, NearName.IsIn($"Un jeu : {title}, sorti autrefois.", name));
    }

    [Fact]
    public async Task A_model_number_is_never_searched_with_a_mistake()
    {
        using var handler = new Handler(_ => Search(["Casio PB-1000"]));
        using var services = Create(handler);
        Assert.False(Assert.Single((await services.GetRequiredService<IWebLookup>().SearchAsync(PocketComputer, None)).DistinctBy(page => page.Title)).IsLikely);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task An_infobox_becomes_clean_values()
    {
        using var handler = new Handler(_ => Page(Article));
        using var services = Create(handler);
        var page = new WebPage("en", "Canon V-20", new Uri("https://en.wikipedia.org/wiki/Canon_V-20"), true);

        var facts = (await services.GetRequiredService<IWebLookup>().ReadAsync(page, Query, None)).Facts;

        Assert.Equal(
            new Dictionary<FactField, string>
            {
                [FactField.Year] = "1983",
                [FactField.Family] = "MSX",
                [FactField.Processor] = "NEC 780C @ 3.25 MHz",
                [FactField.Memory] = "64 Ko",
                [FactField.Display] = "256 × 192; TMS9918A",
                [FactField.BuiltInLanguage] = "MSX BASIC",
            },
            facts);

        var text = await services.GetRequiredService<IWebLookup>().ReadTextAsync(page, None);
        Assert.Contains("CPU : NEC 780C @ 3.25 MHz\n", text, StringComparison.Ordinal);
        Assert.Contains("It is unlike an Atari.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tavily_receives_the_words_and_unsafe_pages_are_left_out()
    {
        using var handler = new Handler(request => request.RequestUri!.AbsolutePath == "/usage"
            ? """{"key":{"usage":3,"limit":null},"account":{"plan_usage":7,"plan_limit":1000}}"""
            : """
              {"answer":"Un résumé","results":[{"title":"Un","url":"https://a.test/1","content":"Extrait","raw_content":"Page entière"},
              {"title":"Deux","url":"http://b.test","content":"x"},{"title":"Trois","url":"javascript:alert(1)","content":"x"},
              {"title":"Quatre","url":"https://c.test","content":"","raw_content":null}]}
              """);
        using var services = Create(handler);
        var search = services.GetRequiredService<IWebSearch>();

        var found = await search.SearchAsync("tvly-cle", "Canon V-20", isDeep: true, None);
        Assert.Equal("Un résumé", found.Summary);
        Assert.Equal([new FoundPage("Un", new Uri("https://a.test/1"), "Extrait\nPage entière")], found.Pages);
        Assert.Equal(new SearchCredits(7, 1000), await search.CheckAsync("tvly-cle", None));
        Assert.Equal(["https://api.tavily.com/search", "https://api.tavily.com/usage"], handler.Requests.Select(request => request.Address.AbsoluteUri));
        Assert.Equal("Canon V-20", JsonNode.Parse(handler.Requests[0].Body!)!["query"]!.GetValue<string>());
        Assert.Equal("advanced", JsonNode.Parse(handler.Requests[0].Body!)!["search_depth"]!.GetValue<string>());
        Assert.DoesNotContain("tvly-cle", handler.Requests[0].Body, StringComparison.Ordinal);
        Assert.All(handler.Keys, key => Assert.Equal("Bearer tvly-cle", key));
    }

    [Theory]
    [InlineData(401, LookupProblem.RefusedKey)]
    [InlineData(432, LookupProblem.NoCredit)]
    [InlineData(429, LookupProblem.TooManyRequests)]
    [InlineData(200, LookupProblem.UnexpectedAnswer)]
    public async Task Tavily_failures_are_explained(int status, LookupProblem expected)
    {
        using var handler = new Handler(_ => "[]") { Status = (HttpStatusCode)status };
        using var services = Create(handler);
        Assert.Equal(expected, (await Assert.ThrowsAsync<LookupException>(() =>
            services.GetRequiredService<IWebSearch>().SearchAsync("tvly-cle", "Canon", isDeep: false, None))).Problem);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "", LookupProblem.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError, "", LookupProblem.UnexpectedAnswer)]
    [InlineData(HttpStatusCode.Redirect, "", LookupProblem.UnexpectedAnswer)]
    [InlineData(HttpStatusCode.OK, "<html>", LookupProblem.UnexpectedAnswer)]
    [InlineData(HttpStatusCode.OK, "{}", LookupProblem.UnexpectedAnswer)]
    [InlineData(HttpStatusCode.OK, "[]", LookupProblem.UnexpectedAnswer)]
    public async Task Failures_are_explained(HttpStatusCode status, string body, LookupProblem expected)
    {
        using var handler = new Handler(_ => body) { Status = status };
        using var services = Create(handler);
        var server = new AiServer(new Uri("http://localhost:1234/v1"), "qwen");

        Assert.Equal(expected, (await Assert.ThrowsAsync<LookupException>(() =>
            services.GetRequiredService<IWebLookup>().SearchAsync(Query, None))).Problem);
        Assert.Equal(expected, (await Assert.ThrowsAsync<LookupException>(() =>
            services.GetRequiredService<IAiLookup>().DescribeAsync(server, Query, null, None))).Problem);
    }

    [Theory]
    [InlineData("Genre(s)", "Horizontal scrolling shooter", "Jeu", "Shoot'em up")]
    [InlineData("Genres", "Action-adventure, platform", "Jeu", "Plateforme")]
    [InlineData("Genre", "Run and gun", "Jeu", "Run and gun")]
    [InlineData("Type", "Word processor", null, "Traitement de textes")]
    public async Task A_genre_is_not_a_type(string label, string value, string? type, string genre)
    {
        using var handler = new Handler(_ => Page($"""
            <table class="infobox"><tbody><tr><th>Publisher(s)</th><td>:Konami</td></tr><tr><th>{label}</th><td>{value}</td></tr></tbody></table>
            """));
        using var services = Create(handler);
        var query = new FactQuery(HardwareKind.Software, "Nemesis 2", null)
        {
            Choices = new Dictionary<FactField, IReadOnlyList<string>>
            {
                [FactField.SoftwareType] = ["Jeu", "Utilitaire"],
                [FactField.SoftwareGenre] = ["Plateforme", "Shoot'em up", "Traitement de textes"],
            },
        };

        var facts = (await services.GetRequiredService<IWebLookup>()
            .ReadAsync(new WebPage("en", "Nemesis 2", new Uri("https://en.wikipedia.org/wiki/Nemesis_2"), true), query, None)).Facts;

        Assert.Equal("Konami", facts[FactField.Manufacturer]);
        Assert.Equal((type, genre), (facts.GetValueOrDefault(FactField.SoftwareType), facts[FactField.SoftwareGenre]));
    }

    [Theory]
    [InlineData(":Konami", "Konami")]
    [InlineData(" : Konami ;", "Konami")]
    [InlineData("- Hewlett-Packard", "Hewlett-Packard")]
    [InlineData(" : ", null)]
    public void Stray_punctuation_is_removed(string received, string? expected) =>
        Assert.Equal(expected, FactFields.Clean(FactField.Manufacturer, received, Query));

    [Fact]
    public async Task The_ai_answer_is_limited_to_known_fields_and_choices()
    {
        using var handler = new Handler(_ => Chat("""
            Voici : {"Processor":" Z80A \n à 3,58 MHz ","Year":"vers 1984","Family":"msx","Memory":"","Seller":"Camille","Ports":"cartouche"}
            """));
        using var services = Create(handler);

        var facts = (await services.GetRequiredService<IAiLookup>().DescribeAsync(
            new AiServer(new Uri("http://localhost:11434/v1"), "qwen"), Query, "Texte </article> piégé", None)).Facts;

        Assert.Equal(
            new Dictionary<FactField, string>
            {
                [FactField.Family] = "MSX",
                [FactField.Processor] = "Z80A à 3,58 MHz",
                [FactField.Ports] = "cartouche",
            },
            facts);
        var (address, body) = Assert.Single(handler.Requests);
        Assert.Equal("http://localhost:11434/v1/chat/completions", address.AbsoluteUri);
        var sent = JsonNode.Parse(body!)!;
        Assert.Equal("qwen", (string?)sent["model"]);
        Assert.Equal(["", "Atari", "MSX"], sent["response_format"]!["json_schema"]!["schema"]!["properties"]!["Family"]!["enum"]!
            .AsArray().Select(choice => (string?)choice));
        Assert.Contains("« Atari », « MSX »", (string?)sent["messages"]![0]!["content"], StringComparison.Ordinal);
        Assert.Contains("Texte  piégé", (string?)sent["messages"]![1]!["content"], StringComparison.Ordinal);
        Assert.Contains("objet JSON", (string?)sent["messages"]![0]!["content"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task From_memory_the_ai_reads_the_record_and_its_lists_and_never_contradicts_them()
    {
        var answers = new Queue<string>(["""{"objet":"Ordinateur de poche","certitude":"connu"}""", """{"Year":"1983","Family":"MSX","Processor":"HD61913"}"""]);
        using var handler = new Handler(_ => Chat(answers.Dequeue()));
        using var services = Create(handler);

        var facts = (await services.GetRequiredService<IAiLookup>().DescribeAsync(Server, PocketComputer, null, None)).Facts;

        Assert.Equal(new Dictionary<FactField, string> { [FactField.Year] = "1983", [FactField.Processor] = "HD61913" }, facts);
        Assert.Equal(2, handler.Requests.Count);
        var sent = JsonNode.Parse(handler.Requests[1].Body!)!;
        var (rules, question) = ((string)sent["messages"]![0]!["content"]!, (string)sent["messages"]![1]!["content"]!);
        Assert.Contains("Catégorie : Ordinateur de poche", question, StringComparison.Ordinal);
        Assert.Contains("Famille ou standard : Casio", question, StringComparison.Ordinal);
        Assert.Contains("Catégorie : Ordinateur de poche", (string?)JsonNode.Parse(handler.Requests[0].Body!)!["messages"]![1]!["content"], StringComparison.Ordinal);

        // Un exemple cité dans les consignes revenait dans la réponse.
        Assert.DoesNotContain("MSX", rules + question, StringComparison.Ordinal);
        Assert.Null(sent["response_format"]!["json_schema"]!["schema"]!["properties"]!["Family"]);
    }

    [Fact]
    public async Task An_ai_that_does_not_know_the_item_proposes_nothing()
    {
        using var handler = new Handler(_ => Chat("""{"objet":"?","certitude":"peu connu"}"""));
        using var services = Create(handler);
        var sheet = await services.GetRequiredService<IAiLookup>().DescribeAsync(Server, PocketComputer, null, None);
        Assert.True(sheet.IsUnknown);
        Assert.Empty(sheet.Facts);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("peu connu", false, true)]
    [InlineData("connu", false, false)]
    [InlineData("inconnu", true, false)]
    public async Task Software_the_ai_knows_little_is_proposed_with_a_warning(string certainty, bool isUnknown, bool isUncertain)
    {
        var answers = new Queue<string>([$$"""{"objet":"Jeu de tir","certitude":"{{certainty}}"}""", """{"Year":"1999","SoftwareGenre":"Tir"}"""]);
        using var handler = new Handler(_ => Chat(answers.Dequeue()));
        using var services = Create(handler);

        var sheet = await services.GetRequiredService<IAiLookup>().DescribeAsync(
            Server, new FactQuery(HardwareKind.Software, "Half-Life: Opposing Force", "Sierra"), null, None);

        Assert.Equal((isUnknown, isUncertain), (sheet.IsUnknown, sheet.IsUncertain));
        Assert.Equal(isUnknown ? null : "1999", sheet.Facts.GetValueOrDefault(FactField.Year));
    }

    [Theory]
    [InlineData("vlm", null, true)]
    [InlineData("llm", null, false)]
    [InlineData(null, "vision", true)]
    [InlineData(null, "tools", false)]
    [InlineData(null, null, true)]
    public async Task A_photo_goes_only_to_a_model_that_sees(string? lmStudioType, string? ollamaCapability, bool isSent)
    {
        using var handler = new Handler(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/v0/models" when lmStudioType is not null => $$"""{"data":[{"id":"autre","type":"llm"},{"id":"qwen","type":"{{lmStudioType}}"}]}""",
            "/api/show" when ollamaCapability is not null => $$"""{"capabilities":["completion","{{ollamaCapability}}"]}""",
            "/v1/chat/completions" => Chat("""{"textes":"SIERRA, 1999","Manufacturer":"Sierra","Year":"1999"}"""),
            _ => """{"error":"Unexpected endpoint"}""",
        });
        using var services = Create(handler);

        var seen = await services.GetRequiredService<IAiLookup>().ReadPhotoAsync(
            Server, new FactQuery(HardwareKind.Software, "Opposing Force", "Secret") { Known = new Dictionary<FactField, string> { [FactField.Year] = "2001" } },
            new byte[] { 1, 2, 3 }, None);

        var chats = handler.Requests.Where(request => request.Address.AbsolutePath.EndsWith("completions", StringComparison.Ordinal)).ToList();
        if (!isSent)
        {
            Assert.Null(seen);
            Assert.Empty(chats);
            return;
        }

        Assert.Equal(new Dictionary<FactField, string> { [FactField.Manufacturer] = "Sierra", [FactField.Year] = "1999" }, seen!.Facts);
        var content = JsonNode.Parse(Assert.Single(chats).Body!)!["messages"]![1]!["content"]!;
        Assert.Equal("data:image/jpeg;base64,AQID", (string?)content[1]!["image_url"]!["url"]);

        // Une valeur déjà saisie reviendrait comme si elle était écrite sur la photo.
        Assert.DoesNotContain("2001", (string?)content[0]!["text"], StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", (string?)content[0]!["text"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_chat_answer_arrives_in_pieces()
    {
        using var handler = new Handler(_ => """
            : ping

            data: {"choices":[{"delta":{"role":"assistant","content":""}}]}

            data: {"choices":[{"delta":{"reasoning_content":"Je pense"}}]}

            data: {"choices":[{"delta":{"content":"Un "}}]}
            data: {"choices":[{"delta":{"content":"Z80."}}]}
            data: {"choices":[],"usage":{}}
            data: [DONE]
            data: {"choices":[{"delta":{"content":"trop tard"}}]}
            """);
        using var services = Create(handler);
        var parts = new List<string>();
        await foreach (var part in services.GetRequiredService<IAiChat>().AnswerAsync(
            Server, [new(ChatTurnRole.Instructions, "Règles"), new(ChatTurnRole.User, "Quel processeur ?")], None))
        {
            parts.Add(part);
        }

        Assert.Equal(["Un ", "Z80."], parts);
        var sent = JsonNode.Parse(Assert.Single(handler.Requests).Body!)!;
        Assert.True((bool)sent["stream"]!);
        Assert.Equal(["system", "user"], sent["messages"]!.AsArray().Select(turn => (string?)turn!["role"]));
    }

    [Theory]
    [InlineData("""{"choix":"autre"}""", "autre")]
    [InlineData("""<think>"informatique" ou non</think> { "choix" : "AUTRE" }""", "autre")]
    [InlineData("Je ne sais pas", null)]
    public async Task A_choice_is_one_of_the_choices(string answer, string? expected)
    {
        using var handler = new Handler(_ => Chat(answer));
        using var services = Create(handler);
        Assert.Equal(expected, await services.GetRequiredService<IAiChat>().ChooseAsync(
            Server, [new(ChatTurnRole.User, "Question")], ["informatique", "autre"], None));
    }

    [Fact]
    public async Task Fields_are_limited_by_the_server_and_empty_ones_are_absent()
    {
        using var handler = new Handler(_ => Chat("""<think>{}</think>{"famille":"MSX","annee":1984,"boite":" ","inconnu":"x"}"""));
        using var services = Create(handler);
        var found = await services.GetRequiredService<IAiChat>().ExtractAsync(
            Server, [new(ChatTurnRole.User, "?")], [new("famille", ["MSX", "msx", "MSX"]), new("annee"), new("boite", ["oui"])], None);
        Assert.Equal(new Dictionary<string, string> { ["famille"] = "MSX", ["annee"] = "1984" }, found);

        var schema = JsonNode.Parse(Assert.Single(handler.Requests).Body!)!["response_format"]!["json_schema"]!["schema"]!;
        Assert.Equal(["", "MSX", "msx"], schema["properties"]!["famille"]!["enum"]!.AsArray().Select(value => (string?)value));
        Assert.Null(schema["properties"]!["annee"]!["enum"]);
        Assert.Equal(["famille", "annee", "boite"], schema["required"]!.AsArray().Select(value => (string?)value));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "")]
    [InlineData(HttpStatusCode.OK, "data: {\"error\":\"contexte trop long\"}")]
    [InlineData(HttpStatusCode.OK, "data: <html>")]
    public async Task A_broken_chat_answer_is_explained(HttpStatusCode status, string body)
    {
        using var handler = new Handler(_ => body) { Status = status };
        using var services = Create(handler);
        var failure = await Assert.ThrowsAsync<LookupException>(async () =>
        {
            await foreach (var part in services.GetRequiredService<IAiChat>().AnswerAsync(Server, [new(ChatTurnRole.User, "?")], None))
            {
                Assert.Fail(part);
            }
        });
        Assert.Equal(LookupProblem.UnexpectedAnswer, failure.Problem);
    }

    [Theory]
    [InlineData("""{"data":[{"id":"qwen"},{"id":"Llama"}]}""", new[] { "Llama", "qwen" })]
    [InlineData("""{"data":null}""", new string[0])]
    public async Task Installed_models_are_listed(string body, string[] expected)
    {
        using var handler = new Handler(_ => body);
        using var services = Create(handler);
        Assert.Equal(expected, await services.GetRequiredService<IAiLookup>().ListModelsAsync(new Uri("http://localhost:1234/v1"), None));
        Assert.Equal("http://localhost:1234/v1/models", handler.Requests[0].Address.AbsoluteUri);
    }

    [Fact]
    public async Task A_model_is_downloaded_only_from_its_trusted_servers()
    {
        var model = ModelLibrary.Catalog[0];
        using var handler = new Handler(_ => "GGUF");
        using var services = Create(handler);
        await using (var content = await services.GetRequiredService<IModelSource>().OpenAsync(model, 0, None))
        {
            using var reader = new StreamReader(content);
            Assert.Equal("GGUF", await reader.ReadToEndAsync(None));
        }

        foreach (var (next, requests) in new[] { ("https://exemple.test/x", 1), ("http://cdn.hf.co/x", 1), ("https://faux-hf.co/x", 1), ("https://us.aws.cdn.hf.co/x", 4) })
        {
            using var redirecting = new Handler(_ => string.Empty) { Status = HttpStatusCode.Found, Next = new Uri(next) };
            using var redirected = Create(redirecting);
            await Assert.ThrowsAsync<LookupException>(() => redirected.GetRequiredService<IModelSource>().OpenAsync(model, 10, None));
            Assert.Equal(requests, redirecting.Requests.Count);
        }
    }

    private static string Search(string[] titles) => JsonSerializer.Serialize(
        new { query = new { search = titles.Select(title => new { title }) } });

    private static string Page(string text) => JsonSerializer.Serialize(new { parse = new { text } });

    private static string Chat(string content) => JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } });

    private static ServiceProvider Create(HttpMessageHandler handler) =>
        new ServiceCollection().AddApplicationModule().AddOnlineModule(handler)
            .AddSingleton(new AppSettings(new NoPreferences())).BuildServiceProvider();

    private sealed class NoPreferences : IPreferences
    {
        public string? Find(string key) => null;

        public void Save(string key, string value) => throw new NotSupportedException();
    }

    private sealed class Handler(Func<HttpRequestMessage, string> answer) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;

        public Uri? Next { get; init; }

        public List<(Uri Address, string? Body)> Requests { get; } = [];

        public List<string?> Keys { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Keys.Add(request.Headers.Authorization?.ToString());
            Requests.Add((request.RequestUri!, request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
            var response = new HttpResponseMessage(Status) { Content = new StringContent(answer(request)) };
            response.Headers.Location = Next;
            return response;
        }
    }
}
