using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class NaturalSearchTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();

    private IHardwareService Hardware => _database.Get<IHardwareService>();

    public async ValueTask InitializeAsync()
    {
        await _database.Storage.InitializeAsync(None);
        var day = new DateOnly(2026, 3, 4);
        HardwareDraft[] drafts =
        [
            new() { Kind = HardwareKind.Machine, Name = "Commodore 64", Manufacturer = "Commodore", Family = "Commodore", Year = 1982, Working = WorkingState.Working, Location = "SECRET cave" },
            new() { Kind = HardwareKind.Machine, Name = "VIC-20", Manufacturer = "Commodore", Family = "Commodore", Year = 1980, Working = WorkingState.Working, HasOriginalBox = true },
            new() { Kind = HardwareKind.Machine, Name = "Commodore 128", Manufacturer = "Commodore", Family = "Commodore", Year = 1985, Working = WorkingState.NotWorking },
            new() { Kind = HardwareKind.Machine, Name = "V-20", Manufacturer = "Canon", Family = "MSX", Year = 1984, Sale = new(day, null, null, null, "SECRET", null, null) },
            new() { Kind = HardwareKind.Machine, Name = "Sans date", Manufacturer = "Canon", Family = "MSX", Loans = [new() { Borrower = "SECRET", Purpose = null, LentOn = day }] },
            new() { Kind = HardwareKind.Software, Name = "Nemesis 2", Manufacturer = "Konami", Medium = "Cartouche", Compatibilities = [new("MSX", null, null)] },
        ];
        foreach (var draft in drafts)
        {
            Assert.NotNull((await Hardware.SaveAsync(draft, true, None)).Id);
        }
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_sentence_becomes_verified_filters_and_the_database_answers()
    {
        Answer(("fonctionnement", "fonctionne"), ("boite", "non"));
        var filter = await UnderstandAsync("mes Commodore d’avant 1985 qui marchent mais sans boîte");
        Assert.Equal(
            new HardwareFilter { Family = "Commodore", YearTo = 1984, Working = WorkingState.Working, HasOriginalBox = false }, filter);
        Assert.Equal(["Commodore 64"], await FindAsync(HardwareKind.Machine, filter));
    }

    [Fact]
    public async Task An_English_sentence_is_understood_too()
    {
        Answer(("fonctionnement", "fonctionne"), ("boite", "non"));
        Assert.Equal(
            new HardwareFilter { Family = "Commodore", YearTo = 1984, Working = WorkingState.Working, HasOriginalBox = false },
            await UnderstandAsync("my Commodore machines from before 1985 that work but have no box"));
    }

    [Fact]
    public async Task What_the_sentence_does_not_say_is_ignored()
    {
        Answer(("fonctionnement", "cassé de partout"), ("boite", "non"), ("prete", "oui"), ("vendu", "oui"), ("nom_du_modele", "DROP TABLE Atari"));
        Assert.Equal(new HardwareFilter { Manufacturer = "Canon" }, await UnderstandAsync("montre les Canon qui marchent avec une boîte"));
        Assert.Equal(["fonctionnement", "boite"], _database.Ai.AskedFields.Select(field => field.Name));
    }

    [Theory]
    [InlineData("les MSX des années 80", 1980, 1989)]
    [InlineData("80s MSX machines", 1980, 1989)]
    [InlineData("les MSX de 1984", 1984, 1984)]
    [InlineData("MSX sortis après 1985", 1986, null)]
    [InlineData("MSX depuis 85", 1985, null)]
    [InlineData("MSX jusqu’en 1985", null, 1985)]
    [InlineData("MSX d’avant l’année 1985", null, 1984)]
    [InlineData("MSX entre 1987 et 1984", 1984, 1987)]
    [InlineData("MSX après 1983 et avant 1986", 1984, 1985)]
    [InlineData("MSX older than 1985", null, 1984)]
    [InlineData("MSX machines from 1984", 1984, 1984)]
    [InlineData("MSX up to 1985", null, 1985)]
    [InlineData("MSX 1200", null, null)]
    [InlineData("MSX de 1541", null, null)]
    [InlineData("MSX de 9999", null, null)]
    public async Task The_application_reads_years_itself(string sentence, int? from, int? to)
    {
        var filter = await UnderstandAsync(sentence);
        Assert.Equal(("MSX", from, to), (filter.Family, filter.YearFrom, filter.YearTo));
        Assert.Empty(_database.Ai.Asked);
    }

    [Theory]
    [InlineData("consoles de jeux", "Console de jeux", null)]
    [InlineData("calculatrices", "Calculatrice", null)]
    [InlineData("Microsoft", null, "Microsoft")]
    [InlineData("HB-75", null, "HB 75")]
    [InlineData("Deluxe Paint pour tous", null, "Deluxe Paint")]
    [InlineData("Vieux ordinateurs à garder", null, null)]
    [InlineData("je cherche un vieux Philips VG 8235", null, "Philips VG 8235")]
    public async Task Names_come_from_the_lists_or_are_searched_as_words(string sentence, string? category, string? words)
    {
        var filter = await UnderstandAsync(sentence);
        Assert.Equal((category, words), (filter.Category, filter.Words));
    }

    [Fact]
    public async Task Lists_places_and_people_are_never_sent()
    {
        Answer(("prete", "oui"));
        var filter = await UnderstandAsync("ce qui est à la cave ou prêté");
        Assert.Equal(new HardwareFilter { Location = "SECRET cave", IsLent = true }, filter);
        Assert.Equal(["Commodore 64"], await FindAsync(HardwareKind.Machine, filter with { IsLent = null }));

        var sent = string.Join('\n', Assert.Single(_database.Ai.Asked).Select(turn => turn.Text)
            .Concat(_database.Ai.AskedFields.SelectMany(field => field.Choices ?? [])));
        Assert.Contains("ce qui est à la cave", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("Commodore", sent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Loans_sales_software_and_words_can_be_searched()
    {
        Assert.Equal(["Sans date"], await FindAsync(HardwareKind.Machine, new() { IsLent = true }));
        Assert.Equal(["V-20"], await FindAsync(HardwareKind.Machine, new() { IsSold = true }));
        Assert.Equal(["Commodore 128", "Commodore 64"], await FindAsync(HardwareKind.Machine, new() { Family = "Commodore", Words = "commodore", HasOriginalBox = false }));

        Answer(("nom_du_modele", "nemesis"));
        var filter = await UnderstandAsync("mes jolies cartouches MSX nemesis", HardwareKind.Software);
        Assert.Equal(new HardwareFilter { Family = "MSX", Medium = "Cartouche", Words = "nemesis" }, filter);
        Assert.Equal(["Nemesis 2"], await FindAsync(HardwareKind.Software, filter));
    }

    [Theory]
    [InlineData("mes jeux de plateforme", "Jeu", "Plateforme")]
    [InlineData("jeux shoot'em up", "Jeu", "Shoot'em up")]
    [InlineData("shmup MSX", null, "Shoot'em up")]
    [InlineData("mes jeux de rôle", null, "Jeu de rôle")]
    [InlineData("utilitaires de traitement de texte", "Utilitaire", "Traitement de textes")]
    public async Task A_genre_is_recognised_under_its_usual_names(string sentence, string? type, string genre)
    {
        var filter = await UnderstandAsync(sentence, HardwareKind.Software);
        Assert.Equal((type, genre), (filter.Category, filter.Genre));
    }

    [Theory]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task An_empty_or_endless_sentence_is_not_sent(string? sentence)
    {
        Assert.Equal(HardwareFilter.Empty, await UnderstandAsync(sentence ?? new string('a', 501)));
        Assert.Empty(_database.Ai.Asked);
    }

    private void Answer(params (string Field, string Value)[] fields)
    {
        foreach (var (field, value) in fields)
        {
            _database.Ai.Fields[field] = value;
        }
    }

    private Task<HardwareFilter> UnderstandAsync(string sentence, HardwareKind kind = HardwareKind.Machine, bool usesPersonalData = true) =>
        _database.Get<INaturalSearch>().UnderstandAsync(kind, sentence, new AiServer(new Uri("http://localhost:1234/v1"), "qwen"), usesPersonalData, None);

    private async Task<IEnumerable<string>> FindAsync(HardwareKind kind, HardwareFilter filter) =>
        (await Hardware.FindAsync(kind, filter, None)).Select(found => found.Name);
}
