using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Hardware;

public enum DraftProblem
{
    NameRequired,
    InvalidListName,
    TextTooLong,
    InvalidYear,
    InvalidPrice,
    InvalidCurrency,
    InvalidCountry,
    InvalidEstimate,
    InvalidAccessory,
    InvalidSpec,
    TooManyRows,
}

/// <summary>Règles de saisie, appliquées aussi aux données importées.</summary>
public static class HardwareValidator
{
    public const int MaxShortText = 200;
    public const int MaxLongText = 20_000;
    public const int MaxRows = 500;
    public const int MaxQuantity = 999;
    public const decimal MaxPrice = 10_000_000;

    /// <summary>Le premier calculateur commercial date de 1820 : l'arithmomètre.</summary>
    public const int MinYear = 1820;

    public static int MaxYear => DateTime.Today.Year + 1;

    public static IReadOnlySet<DraftProblem> Validate(HardwareDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var problems = new HashSet<DraftProblem>();

        void Require(bool condition, DraftProblem problem)
        {
            if (!condition)
            {
                problems.Add(problem);
            }
        }

        Require(!string.IsNullOrWhiteSpace(draft.Name), DraftProblem.NameRequired);
        Require(
            new[] { draft.Family, draft.Category, draft.Location }
                .All(name => string.IsNullOrWhiteSpace(name) || ReferenceEntry.IsValidName(name)),
            DraftProblem.InvalidListName);
        Require(
            new[]
            {
                draft.Name, draft.Manufacturer, draft.PeripheralType, draft.Processor, draft.Memory, draft.Display,
                draft.Sound, draft.BuiltInLanguage, draft.SerialNumber, draft.Seller,
            }
                .Concat(draft.Specs.Select(spec => spec.Name))
                .Concat(draft.Accessories.Select(accessory => accessory.Name))
                .Concat(draft.Estimates.Select(estimate => estimate.Source))
                .Concat(draft.Attachments.Select(attachment => attachment.Caption))
                .All(text => text is null || text.Length <= MaxShortText),
            DraftProblem.TextTooLong);
        Require(
            new[] { draft.Ports, draft.Modifications, draft.Notes }
                .Concat(draft.Specs.Select(spec => spec.Value))
                .Concat(draft.Accessories.Select(accessory => accessory.Note))
                .Concat(draft.Estimates.Select(estimate => estimate.Note))
                .All(text => text is null || text.Length <= MaxLongText),
            DraftProblem.TextTooLong);
        Require(draft.Year is null || (draft.Year >= MinYear && draft.Year <= MaxYear), DraftProblem.InvalidYear);
        Require(draft.PurchasePrice is null || IsPrice(draft.PurchasePrice.Value), DraftProblem.InvalidPrice);
        Require(draft.PurchasePrice is null || IsCurrency(draft.PurchaseCurrency), DraftProblem.InvalidCurrency);
        Require(
            draft.Specs.All(spec => !string.IsNullOrWhiteSpace(spec.Name) && !string.IsNullOrWhiteSpace(spec.Value)),
            DraftProblem.InvalidSpec);
        Require(
            draft.Accessories.All(accessory =>
                !string.IsNullOrWhiteSpace(accessory.Name) && accessory.Quantity is >= 1 and <= MaxQuantity),
            DraftProblem.InvalidAccessory);
        Require(
            draft.Estimates.All(estimate => estimate.Low is { } low && IsPrice(low)
                && (estimate.High is null || (IsPrice(estimate.High.Value) && estimate.High >= low))),
            DraftProblem.InvalidEstimate);
        Require(draft.Estimates.All(estimate => IsCurrency(estimate.Currency)), DraftProblem.InvalidCurrency);
        Require(
            draft.Estimates.All(estimate => estimate.Country is { Length: 2 } country && country.All(char.IsAsciiLetterUpper)),
            DraftProblem.InvalidCountry);
        Require(
            new[] { draft.Specs.Count, draft.Accessories.Count, draft.Estimates.Count, draft.Attachments.Count }
                .All(count => count <= MaxRows),
            DraftProblem.TooManyRows);
        return problems;
    }

    private static bool IsPrice(decimal value) => value is >= 0 and <= MaxPrice;

    private static bool IsCurrency(string? code) =>
        code?.Trim() is { Length: 3 } trimmed && trimmed.All(char.IsAsciiLetter);
}
