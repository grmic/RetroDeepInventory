using System.Globalization;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Data.Tests;

public sealed class QueryTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();

    private IHardwareService Hardware => _database.Get<IHardwareService>();

    public async ValueTask InitializeAsync()
    {
        await _database.Storage.InitializeAsync(None);
        var good = (await _database.Get<IReferenceListService<Condition>>().ListAsync(None))[1];
        var day = new DateOnly(2026, 3, 4);
        EstimateDraft Estimate(decimal low, decimal? high) => new(day, low, high, "CHF", "CH", null, null);
        HardwareDraft[] drafts =
        [
            new() { Kind = HardwareKind.Machine, Name = "HB-75", Manufacturer = "Sony", Family = "MSX", Year = 1984, Working = WorkingState.Working, HasOriginalBox = true, Rarity = Rarity.Rare, ConditionId = good.Id, Estimates = [Estimate(80, 120)], PurchasePrice = 49.9m, PurchaseCurrency = "CHF", PurchaseDate = new(2025, 6, 24) },
            new() { Kind = HardwareKind.Machine, Name = "VG-8235", Manufacturer = "Philips", Family = "MSX", Year = 1986, Working = WorkingState.NotWorking, Rarity = Rarity.Yes, Notes = "Le \"beau\" modèle", Faults = [new(day, "Condensateur", null, null, false)] },
            new() { Kind = HardwareKind.Machine, Name = "Amiga 500", Manufacturer = "Commodore", Family = "Amiga", Year = 1987, Location = "Étagère du haut", Loans = [new() { Borrower = "Ana", LentOn = day }], Estimates = [Estimate(150, null)] },
            new() { Kind = HardwareKind.Machine, Name = "Sans date", Manufacturer = "Texas Instruments", Faults = [new(day, "Clavier", null, "Nettoyé", true)] },
            new() { Kind = HardwareKind.Machine, Name = "Vendue", Family = "MSX", Year = 1983, Sale = new(day, 60, null, "CHF", "Léo", null, null) },
            new() { Kind = HardwareKind.Software, Name = "Nemesis", Manufacturer = "Konami", Platform = "MSX", IsOriginalCopy = true },
            new() { Kind = HardwareKind.Software, Name = "Turrican", Compatibilities = [new("Amiga", null, null, "AmigaOS")], IsOriginalCopy = false },
            new() { Kind = HardwareKind.Software, Name = "Inconnu" },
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

    [Theory]
    [InlineData("? machine:MSX and NOT Prixestimé", "VG-8235")]
    [InlineData("? machine:msx et pas prix-estimé", "VG-8235")]
    [InlineData("?machine:MSX sans prixestimé", "VG-8235")]
    [InlineData("? prixestimé", "Amiga 500, HB-75")]
    [InlineData("? prixestimé:*", "Amiga 500, HB-75")]
    [InlineData("? prixestimé > 100", "Amiga 500, HB-75")]
    [InlineData("? prixestimé>=150", "Amiga 500")]
    [InlineData("? prixpayé=49,90", "HB-75")]
    [InlineData("? année=1984 ou année>=1987", "Amiga 500, HB-75")]
    [InlineData("? ANNEE!=1984 && machine:msx", "VG-8235")]
    [InlineData("? pas année", "Sans date")]
    [InlineData("? machine:amiga ou machine:msx et boîte", "Amiga 500, HB-75")]
    [InlineData("? (machine:amiga || machine:msx) !boîte", "Amiga 500, VG-8235")]
    [InlineData("? pas (machine:amiga ou machine:msx)", "Sans date")]
    [InlineData("? fabricant:\"texas instruments\"", "Sans date")]
    [InlineData("? fabricant:“texas instruments”", "Sans date")]
    [InlineData("? fabricant=texas", "")]
    [InlineData("? emplacement:etagere", "Amiga 500")]
    [InlineData("? notes:\"\"\"beau\"\"\"", "VG-8235")]
    [InlineData("? fonctionnement:enpanne", "VG-8235")]
    [InlineData("? fonctionnement:\"en panne\"", "VG-8235")]
    [InlineData("? fonctionnement", "HB-75, VG-8235")]
    [InlineData("? fonctionnement:nontesté", "Amiga 500, Sans date")]
    [InlineData("? rareté>=rare", "HB-75")]
    [InlineData("? état", "HB-75")]
    [InlineData("? achat:2025-06", "HB-75")]
    [InlineData("? achat<2025", "")]
    [InlineData("? achat>2025-06-23 et achat<=24.6.2025", "HB-75")]
    [InlineData("? panne", "VG-8235")]
    [InlineData("? prêté", "Amiga 500")]
    [InlineData("? boîte:non et machine", "Amiga 500, VG-8235")]
    [InlineData("? vendu", "Vendue")]
    [InlineData("? prixvente>50", "Vendue")]
    [InlineData("? machine:msx | philips", "VG-8235")]
    [InlineData("? | philips", "VG-8235")]
    [InlineData("? nom:\"'; DROP TABLE HardwareItems; --\"", "")]
    public async Task A_query_finds_the_right_machines(string query, string expected) =>
        Assert.Equal(expected, string.Join(", ", await FindAsync(query)));

    [Fact]
    public async Task A_query_sorts_and_leaves_empty_values_at_the_end()
    {
        Assert.Equal(["Amiga 500", "VG-8235", "HB-75", "Sans date"], await FindAsync("? tri:année-"));
        Assert.Equal(["HB-75", "VG-8235", "Amiga 500", "Sans date"], await FindAsync("? sort:year"));
        Assert.Equal(["VG-8235", "HB-75", "Amiga 500", "Sans date"], await FindAsync("? tri:rareté+ tri:nom+"));
        Assert.Equal(["VG-8235", "HB-75"], await FindAsync("? machine:msx tri:fabricant"));
    }

    [Fact]
    public async Task Machine_also_means_the_platform_or_a_compatible_machine()
    {
        Assert.Equal(["Nemesis"], await FindAsync("? machine:msx", HardwareKind.Software));
        Assert.Equal(["Turrican"], await FindAsync("? machine:amiga", HardwareKind.Software));
        Assert.Equal(["Turrican"], await FindAsync("? original:non", HardwareKind.Software));
        Assert.Equal(["Inconnu", "Turrican"], await FindAsync("? pas original", HardwareKind.Software));
        Assert.Equal(["Turrican"], await FindAsync("? système:amigaos", HardwareKind.Software));
        Assert.Equal(["Turrican"], await FindAsync("? os", HardwareKind.Software));
        Assert.Equal(["Turrican"], await FindAsync("? compatible:amigaos", HardwareKind.Software));
    }

    [Theory]
    [InlineData("?", QueryProblem.Empty)]
    [InlineData("? amiga 500", QueryProblem.UnknownField)]
    [InlineData("? fabricant:texas instruments", QueryProblem.UnknownField)]
    [InlineData("? genre:jeu", QueryProblem.FieldNotHere)]
    [InlineData("? machine>MSX", QueryProblem.OperatorNotAllowed)]
    [InlineData("? machine:", QueryProblem.ValueExpected)]
    [InlineData("? année:1984a", QueryProblem.InvalidValue)]
    [InlineData("? prix>1,234", QueryProblem.InvalidValue)]
    [InlineData("? achat:5/6/1985", QueryProblem.InvalidValue)]
    [InlineData("? achat:2025-02-30", QueryProblem.InvalidValue)]
    [InlineData("? boîte:peut-être", QueryProblem.InvalidValue)]
    [InlineData("? et machine", QueryProblem.ConditionExpected)]
    [InlineData("? machine et", QueryProblem.ConditionExpected)]
    [InlineData("? machine ou", QueryProblem.ConditionExpected)]
    [InlineData("? ou machine", QueryProblem.ConditionExpected)]
    [InlineData("? pas", QueryProblem.ConditionExpected)]
    [InlineData("? ()", QueryProblem.ConditionExpected)]
    [InlineData("? machine)", QueryProblem.UnexpectedText)]
    [InlineData("? & machine", QueryProblem.UnexpectedText)]
    [InlineData("? :msx", QueryProblem.UnexpectedText)]
    [InlineData("? (machine", QueryProblem.UnclosedParenthesis)]
    [InlineData("? nom:\"amiga", QueryProblem.UnclosedQuote)]
    [InlineData("? (tri:nom)", QueryProblem.InvalidSort)]
    [InlineData("? tri:", QueryProblem.InvalidSort)]
    public void A_wrong_query_is_explained(string query, QueryProblem expected)
    {
        var refused = Assert.Throws<QueryException>(() => Read(query));
        Assert.Equal(expected, refused.Problem);
        Assert.NotEmpty(QueryLabels.Describe(refused, HardwareKind.Machine));
    }

    [Fact]
    public void A_query_has_limits()
    {
        Assert.Equal(QueryProblem.TooLong, Assert.Throws<QueryException>(() => Read("?" + new string('!', 1000))).Problem);
        Assert.Equal(QueryProblem.TooDeep, Assert.Throws<QueryException>(() => Read("?" + new string('(', 900))).Problem);
        Assert.Equal(QueryProblem.TooManyConditions, Assert.Throws<QueryException>(() => Read("?" + string.Concat(Enumerable.Repeat(" nom", 41)))).Problem);
    }

    [Fact]
    public void A_query_is_kept_in_one_form_and_shown_in_each_language()
    {
        var french = Read("? machine:MSX pas (prixestimé ou année < 1985) fonctionnement:enpanne tri:année- | Le \"mot\"");
        Assert.Equal("machine:MSX and not (estimate or year<1985) and working:NotWorking sort:year-", french.Query!.ToNeutral());
        Assert.Equal("? machine:MSX et pas (prixestimé ou année<1985) et fonctionnement:enpanne tri:année- | Le \"mot\"", QueryLabels.Write(french));
        InLanguage("en", () =>
        {
            var english = Read($"?{french.Query.ToNeutral()}");
            Assert.Equal(french.Query, english.Query);
            Assert.Equal("? machine:MSX and not (estimate or year<1985) and working:broken sort:year-", QueryLabels.Write(english));

            // Un mot français n'est pas compris en anglais, mais l'anglais l'est partout.
            Assert.Throws<QueryException>(() => Read("? année:1984"));
        });
        Assert.Equal("year=1984", Read("? year=1984").Query!.ToNeutral());
    }

    [Fact]
    public void Every_value_survives_being_written_and_read_again()
    {
        foreach (var value in new[] { "a b", "a|b", "(x)", "*", "a\"b", "l’été", "a&b", "a:b=c" })
        {
            var query = Read($"? nom:\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"").Query!;
            Assert.Equal(query, Read($"? {query.ToNeutral()}").Query);
            Assert.Contains(':', query.ToNeutral());
        }
    }

    /// <summary>Une nouvelle colonne doit avoir son champ, et une nouvelle langue ne doit pas donner deux sens à un mot.</summary>
    [Fact]
    public void Every_column_has_a_field_and_every_word_one_meaning()
    {
        Assert.Equal(Enum.GetValues<TableColumn>(), QueryField.All.SelectMany(field => field.Columns).Distinct().Order());
        var english = new Dictionary<string, string>();
        InLanguage("en", () => Collect(english));
        Assert.All(AppLanguage.All, language => InLanguage(language, () => Collect(new Dictionary<string, string>(english))));

        static void Collect(Dictionary<string, string> meanings)
        {
            void Add(string word, string meaning)
            {
                var folded = QueryVocabulary.Fold(word);
                Assert.NotEmpty(folded);
                Assert.All(word, letter => Assert.True(char.IsLetterOrDigit(letter), word));
                Assert.True(meanings.GetValueOrDefault(folded, meaning) == meaning, $"« {word} » : {meaning} et {meanings.GetValueOrDefault(folded)}");
                meanings[folded] = meaning;
            }

            foreach (var logic in Enum.GetValues<QueryLogic>())
            {
                Add(QueryLabels.Words.WordOf(logic), logic.ToString());
            }

            foreach (var field in QueryField.All)
            {
                Assert.All(QueryLabels.Words.WordsOf(field).Append(field.Id), word => Add(word, field.Id));
                Assert.All(field.Kinds, kind => Assert.NotEmpty(QueryLabels.LabelOf(field, kind)));
                Assert.Distinct(field.Choices.Select(value => QueryLabels.Words.WordOf(field, value)));
            }

            foreach (var kind in Enum.GetValues<HardwareKind>())
            {
                Assert.NotEmpty(QueryLabels.ExamplesFor(kind));
                Assert.NotEmpty(QueryLabels.ExamplesFor(kind, seesPersonalData: false));
                Assert.NotEmpty(QueryLabels.FieldsFor(kind));
            }
        }
    }

    [Fact]
    public async Task Fields_words_and_values_are_suggested_where_they_fit()
    {
        Assert.Contains("prixestimé", await SuggestAsync("? pri"));
        Assert.Equal(["fabricant"], await SuggestAsync("? machine:MSX et fab"));
        Assert.Contains("pas ", await SuggestAsync("? pa"));
        Assert.Equal(["Philips"], await SuggestAsync("? fabricant:ph"));
        Assert.Equal(["\"Texas Instruments\""], await SuggestAsync("? fabricant:\"texas i"));
        Assert.Equal(["enpartie", "enpanne"], await SuggestAsync("? (fonctionnement:en"));
        Assert.Contains("boîte", await SuggestAsync("? !boî"));
        Assert.Equal(["année"], await SuggestAsync("? tri:ann"));
        Assert.Empty(await SuggestAsync("? machine:MSX | fab"));
        Assert.Empty(await SuggestAsync("fab"));
    }

    [Fact]
    public void A_personal_field_is_refused_to_an_account_that_does_not_see_it()
    {
        var refused = Assert.Throws<QueryException>(() =>
            CollectionQuery.Read("? pas emplacement", HardwareKind.Machine, QueryLabels.Words, seesPersonalData: false));
        Assert.Equal(QueryProblem.PersonalField, refused.Problem);
        Assert.All(["fault", "lent", "document", "personal", "price", "serial"], id =>
            Assert.NotNull(QueryField.All.Single(field => field.Id == id).Group));
    }

    [Fact]
    public async Task A_saved_query_is_shown_in_each_language_and_replaced_by_its_name()
    {
        var saved = _database.Get<ISavedQueries>();
        Assert.Equal(SavedQueryOutcome.Added, await saved.SaveAsync(" Étagère ", Read("? emplacement:\"du haut\" tri:année- | amiga"), None));
        Assert.Equal(SavedQueryOutcome.Added, await saved.SaveAsync("Konami", CollectionQuery.Read("? genre:jeu", HardwareKind.Software, QueryLabels.Words), None));
        Assert.Equal(SavedQueryOutcome.InvalidName, await saved.SaveAsync(" ", Read("? photo"), None));
        Assert.Equal(["location:\"du haut\" sort:year- | amiga", "genre:jeu"], (await saved.ListAsync(None)).OrderByDescending(entry => entry.Query).Select(entry => entry.Query));

        var entries = await saved.ListAsync(None);
        InLanguage("fr", () =>
        {
            var line = QueryLabels.LinesOf(entries, HardwareKind.Machine).Single(line => line.Name == "Étagère");
            Assert.Equal("? emplacement:\"du haut\" tri:année- | amiga", line.Text);
            Assert.True(line.IsUsable);
        });
        InLanguage("en", () => Assert.Equal(
            "? location:\"du haut\" sort:year- | amiga", QueryLabels.LinesOf(entries, HardwareKind.Machine).Single(line => line.Name == "Étagère").Text));
        Assert.False(QueryLabels.LinesOf(entries, HardwareKind.Machine).Single(line => line.Name == "Konami").IsUsable);

        // Le nom et le texte peuvent citer un lieu ou une personne.
        Assert.Empty(QueryLabels.LinesOf(entries, HardwareKind.Machine, seesPersonalData: false));
        Assert.Single(QueryLabels.LinesOf(entries, HardwareKind.Software, seesPersonalData: false));

        Assert.Equal(SavedQueryOutcome.Replaced, await saved.SaveAsync("éTAGÈRE", Read("? photo"), None));
        entries = await saved.ListAsync(None);
        Assert.Equal((2, "photo"), (entries.Count, entries.Single(entry => entry.Name == "Étagère").Query));
        await saved.DeleteAsync(entries.Single(entry => entry.Name == "Étagère").Id, None);
        Assert.Equal("Konami", Assert.Single(await saved.ListAsync(None)).Name);
    }

    private static HardwareFilter Read(string query) => CollectionQuery.Read(query, HardwareKind.Machine, QueryLabels.Words);

    private async Task<IReadOnlyList<string>> FindAsync(string query, HardwareKind kind = HardwareKind.Machine)
    {
        var filter = CollectionQuery.Read(query, kind, QueryLabels.Words);
        return [.. (await Hardware.FindAsync(kind, filter, None)).Where(item => filter.IncludesSold || !item.IsSold).Select(item => item.Name)];
    }

    private async Task<IReadOnlyList<string>> SuggestAsync(string text)
    {
        if (QuerySuggester.Locate(text, text.Length, QueryLabels.Words) is not { } caret)
        {
            return [];
        }

        var values = caret.Field is { } field ? await Hardware.ListValuesAsync(HardwareKind.Machine, field, None) : [];
        return [.. QuerySuggester.Suggest(caret, HardwareKind.Machine, QueryLabels.Words, values).Select(choice => choice.Text)];
    }

    private static void InLanguage(string language, Action action)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        try
        {
            action();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}
