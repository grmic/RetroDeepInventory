using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Core.Tests;

public class HardwareValidatorTests
{
    private static readonly DateOnly Day = new(2026, 1, 1);
    private static readonly HardwareDraft Valid = new() { Kind = HardwareKind.Machine, Name = "MO5" };

    public static TheoryData<DraftProblem, HardwareDraft> Invalid => new()
    {
        { DraftProblem.NameRequired, Valid with { Name = " " } },
        { DraftProblem.InvalidListName, Valid with { Family = "a\nb" } },
        { DraftProblem.TextTooLong, Valid with { Processor = new string('x', 201) } },
        { DraftProblem.InvalidYear, Valid with { Year = 1700 } },
        { DraftProblem.InvalidPrice, Valid with { PurchasePrice = -1, PurchaseCurrency = "CHF" } },
        { DraftProblem.InvalidCurrency, Valid with { PurchasePrice = 1, PurchaseCurrency = "francs" } },
        { DraftProblem.InvalidEstimate, Valid with { Estimates = [new(Day, 200, 100, "CHF", "CH", null, null)] } },
        { DraftProblem.InvalidEstimate, Valid with { Estimates = [new(Day, null, null, "CHF", "CH", null, null)] } },
        { DraftProblem.InvalidCountry, Valid with { Estimates = [new(Day, 1, null, "CHF", "Suisse", null, null)] } },
        { DraftProblem.InvalidAccessory, Valid with { Accessories = [new("Câble", 0, true, null, null)] } },
        { DraftProblem.InvalidSpec, Valid with { Specs = [new("Puce", "")] } },
    };

    [Theory]
    [MemberData(nameof(Invalid), DisableDiscoveryEnumeration = true)]
    public void Reports_each_problem(DraftProblem expected, HardwareDraft draft) =>
        Assert.Equal([expected], HardwareValidator.Validate(draft));

    [Fact]
    public void Only_the_name_is_required() => Assert.Empty(HardwareValidator.Validate(Valid));

    [Theory]
    [InlineData("", true)]
    [InlineData("péripherique", true)]
    [InlineData("LECTEUR 1541", true)]
    [InlineData("1541 atari", false)]
    public void Search_finds_every_word(string search, bool found) =>
        Assert.Equal(found, SearchText.Matches(search, "Périphérique", null, "Lecteur", "1541"));
}
