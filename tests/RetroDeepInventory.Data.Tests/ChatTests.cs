using System.Runtime.CompilerServices;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class ChatTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();
    private HardwareDraft _record = null!;

    private IChatService Chat => _database.Get<IChatService>();

    public async ValueTask InitializeAsync()
    {
        await _database.Storage.InitializeAsync(None);
        var day = new DateOnly(2026, 3, 4);
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Amiga 500",
            Manufacturer = "Commodore",
            Processor = "Motorola 68000",
            Faults = [new(day, "Écran vert <fiche>", "Puces nettoyées", null, false)],
            SerialNumber = "SECRET-serie",
            Owner = "SECRET-proprietaire",
            Location = "SECRET-lieu",
            Seller = "SECRET-vendeur",
            Notes = "SECRET-notes",
            PurchasePrice = 987.65m,
            PurchaseCurrency = "CHF",
            Loans = [new() { Borrower = "SECRET-emprunteur", Purpose = "SECRET-motif", LentOn = day }],
            Sale = new(day, 987.65m, null, "CHF", "SECRET-acheteur", "SECRET-contact", "SECRET-vente"),
        };
        var saved = await _database.Get<IHardwareService>().SaveAsync(draft, true, None);
        _record = (await _database.Get<IHardwareService>().GetAsync(saved.Id!.Value, None))!;
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    internal static ChatRequest Ask(HardwareDraft record, string question, Guid? conversation = null, bool readsWikipedia = false) =>
        new(record, conversation, question, new AiServer(new Uri("http://localhost:1234/v1"), "qwen"), readsWikipedia, "Hors sujet.");

    [Fact]
    public async Task A_conversation_is_saved_continued_and_deleted_with_its_record()
    {
        var first = await AskAsync("Quel processeur ?");
        _database.Ai.Topic = "cuisine";
        var refused = await AskAsync("Une recette ?", first.ConversationId);
        Assert.Equal(("Hors sujet.", null), (refused.Message.Text, refused.Message.Model));
        Assert.Single(_database.Ai.Answered);

        _database.Ai.Topic = null;
        _database.Ai.Parts = ["<thi", "nk>Je réfléchis", "</think>\n", "En 1987."];
        var last = await AskAsync("Et en quelle année ?", first.ConversationId);
        Assert.Equal("En 1987.", last.Message.Text);

        // Le refus ne revient pas dans le contexte de la suite.
        Assert.Equal(
            [ChatTurnRole.Instructions, ChatTurnRole.User, ChatTurnRole.Assistant, ChatTurnRole.User],
            _database.Ai.Answered[^1].Select(turn => turn.Role));
        Assert.Equal("Quel processeur ?", Assert.Single(await Chat.ListAsync(_record.Id!.Value, None)).Title);
        Assert.Equal(
            ["Quel processeur ?", "Un 68000.", "Une recette ?", "Hors sujet.", "Et en quelle année ?", "En 1987."],
            (await Chat.ReadAsync(first.ConversationId, None)).Select(message => message.Text));

        // Enregistrer la fiche garde ses conversations. La supprimer les efface.
        await _database.Get<IHardwareService>().SaveAsync(_record with { Year = 1987 }, true, None);
        Assert.Single(await Chat.ListAsync(_record.Id.Value, None));
        await _database.Get<IHardwareService>().DeleteAsync(_record.Id.Value, None);
        Assert.Empty(await Chat.ReadAsync(first.ConversationId, None));
    }

    [Fact]
    public async Task The_ai_receives_the_sheet_and_faults_but_nothing_private()
    {
        await AskAsync("Pourquoi cet écran vert ?");
        var sent = string.Join('\n', _database.Ai.Asked.Concat(_database.Ai.Answered).SelectMany(turns => turns).Select(turn => turn.Text));

        Assert.Contains("Motorola 68000", sent, StringComparison.Ordinal);
        Assert.Contains("Écran vert ‹fiche›", sent, StringComparison.Ordinal);
        Assert.Contains("Puces nettoyées", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("987", sent, StringComparison.Ordinal);
        Assert.Equal(0, _database.Web.Calls);
    }

    [Fact]
    public async Task The_article_is_read_once_and_named_as_the_source()
    {
        var first = await AskAsync("Quel processeur ?", readsWikipedia: true);
        await AskAsync("Et le son ?", first.ConversationId, readsWikipedia: true);

        Assert.Equal("https://en.wikipedia.org/wiki/Amiga_500", first.Message.Source);
        Assert.Contains("texte-article", _database.Ai.Answered[^1][0].Text, StringComparison.Ordinal);
        Assert.Equal(1, _database.Web.Calls);
    }

    [Fact]
    public async Task A_failure_saves_nothing_and_a_cut_answer_is_kept()
    {
        _database.Ai.Parts = [];
        await Assert.ThrowsAsync<LookupException>(() => AskAsync("Vide ?"));
        _database.Ai.FailsAtEnd = true;
        await Assert.ThrowsAsync<LookupException>(() => AskAsync("Coupé avant le premier mot ?"));
        Assert.Empty(await Chat.ListAsync(_record.Id!.Value, None));

        _database.Ai.Parts = ["Un début"];
        Assert.Equal("Un début […]", (await AskAsync("Coupé ?")).Message.Text);
        Assert.Single(await Chat.ListAsync(_record.Id.Value, None));
    }

    [Fact]
    public async Task A_long_conversation_stays_within_the_limits_of_a_small_model()
    {
        Guid? conversation = null;
        _database.Ai.Parts = [new string('r', 900)];
        for (var index = 0; index < 8; index++)
        {
            conversation = (await AskAsync($"Question {index}", conversation)).ConversationId;
        }

        var turns = _database.Ai.Answered[^1];
        Assert.Equal(3, turns.Count(turn => turn.Role == ChatTurnRole.Assistant));
        Assert.Equal("Question 7", turns[^1].Text);
    }

    private Task<ChatAnswer> AskAsync(string question, Guid? conversation = null, bool readsWikipedia = false) =>
        Chat.AskAsync(Ask(_record, question, conversation, readsWikipedia), _ => { }, None);
}

internal sealed class ScriptedAi : IAiChat
{
    public string? Topic { get; set; } = "informatique";

    public string[] Parts { get; set; } = ["Un ", "68000."];

    public bool FailsAtEnd { get; set; }

    public List<IReadOnlyList<ChatTurn>> Asked { get; } = [];

    public List<IReadOnlyList<ChatTurn>> Answered { get; } = [];

    public Task<string?> ChooseAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<string> choices, CancellationToken cancellationToken)
    {
        Asked.Add(turns);
        return Task.FromResult(Topic);
    }

    public Dictionary<string, string> Fields { get; } = [];

    public IReadOnlyList<AiField> AskedFields { get; private set; } = [];

    public Task<IReadOnlyDictionary<string, string>> ExtractAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, CancellationToken cancellationToken)
    {
        Asked.Add(turns);
        AskedFields = fields;
        return Task.FromResult<IReadOnlyDictionary<string, string>>(
            Fields.Where(field => fields.Any(asked => asked.Name == field.Key)).ToDictionary());
    }

    public async IAsyncEnumerable<string> AnswerAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Answered.Add(turns);
        foreach (var part in Parts)
        {
            await Task.Yield();
            yield return part;
        }

        if (FailsAtEnd)
        {
            throw new LookupException(LookupProblem.Unreachable);
        }
    }
}

internal sealed class ScriptedWeb : IWebLookup
{
    public int Calls { get; private set; }

    public Task<IReadOnlyList<WebPage>> SearchAsync(FactQuery query, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult<IReadOnlyList<WebPage>>([new("en", "Amiga 500", new Uri("https://en.wikipedia.org/wiki/Amiga_500"), true)]);
    }

    public Task<string> ReadTextAsync(WebPage page, CancellationToken cancellationToken) => Task.FromResult("texte-article");

    public Task<FactSheet> ReadAsync(WebPage page, FactQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();
}
