using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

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
    InvalidStorage,
    InvalidMediumCount,
    InvalidPageCount,
    InvalidBatteryCount,
    InvalidFault,
    UpkeepTaskRequired,
    BorrowerRequired,
    InvalidLoanDates,
    InvalidSale,
    InvalidSpec,
    InvalidCompatibility,
    NotAnMsxCartridge,
    TooManyRows,
}

/// <summary>Règles de saisie, appliquées aussi aux données importées.</summary>
public static class HardwareValidator
{
    public const int MaxShortText = 200;
    public const int MaxLongText = 20_000;
    public const int MaxRows = 500;
    public const int MaxQuantity = 999;
    public const int MaxPages = 100_000;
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
            new[] { draft.Manufacturer, draft.Family, draft.Category, draft.PeripheralType, draft.SoftwareType, draft.SoftwareGenre, draft.Platform, draft.WorkType, draft.Medium, draft.OperatingSystem, draft.Location }
                .Concat(draft.Compatibilities.SelectMany(compatibility => new[] { compatibility.Family, compatibility.OperatingSystem }))
                .All(name => string.IsNullOrWhiteSpace(name) || ReferenceEntry.IsValidName(name)),
            DraftProblem.InvalidListName);
        Require(
            new[]
            {
                draft.Name, draft.MediumFormat, draft.Authors, draft.Edition, draft.Dimensions, draft.Languages,
                draft.SoftwareVersion, draft.SoftwareLanguage, draft.Connector, draft.Processor, draft.Memory, draft.Display,
                draft.Sound, draft.BuiltInLanguage, draft.KeyboardLayout, draft.GraphicsCard, draft.Battery, draft.SupplyVoltage, draft.SupplyConnector, draft.SupplyReference, draft.Reference, draft.SerialNumber, draft.Owner, draft.Seller,
                draft.Sale?.Buyer, draft.Sale?.Contact,
            }
                .Concat(draft.Specs.Select(spec => spec.Name))
                .Concat(draft.Compatibilities.Select(compatibility => compatibility.Machine))
                .Concat(draft.Storages.SelectMany(storage => new[] { storage.Type, storage.Interface, storage.Capacity }))
                .Concat(draft.Accessories.SelectMany(accessory => new[] { accessory.Name, accessory.Function, accessory.UsedWith }))
                .Concat(draft.Loans.SelectMany(loan => new[] { loan.Borrower, loan.Contact, loan.Purpose, loan.Place }))
                .Concat(draft.Upkeeps.Select(upkeep => upkeep.Task))
                .Concat(draft.Estimates.Select(estimate => estimate.Source))
                .Concat(draft.Attachments.Select(attachment => attachment.Caption))
                .All(text => text is null || text.Length <= MaxShortText),
            DraftProblem.TextTooLong);
        Require(
            new[] { draft.Ports, draft.Modifications, draft.MissingParts, draft.Notes, draft.Sale?.Note }
                .Concat(draft.Specs.Select(spec => spec.Value))
                .Concat(draft.Compatibilities.Select(compatibility => compatibility.Note))
                .Concat(draft.Faults.SelectMany(fault => new[] { fault.Problem, fault.Attempts, fault.Solution }))
                .Concat(draft.Accessories.SelectMany(accessory => new[] { accessory.Note, accessory.Characteristics }))
                .Concat(draft.Upkeeps.Select(upkeep => upkeep.Note))
                .Concat(draft.Loans.Select(loan => loan.Note))
                .Concat(draft.Estimates.Select(estimate => estimate.Note))
                .All(text => text is null || text.Length <= MaxLongText),
            DraftProblem.TextTooLong);
        Require(draft.Year is null || (draft.Year >= MinYear && draft.Year <= MaxYear), DraftProblem.InvalidYear);
        Require(draft.MediumCount is null or (>= 1 and <= MaxQuantity), DraftProblem.InvalidMediumCount);
        Require(draft.PageCount is null or (>= 1 and <= MaxPages), DraftProblem.InvalidPageCount);
        Require(draft.BatteryCount is null or (>= 1 and <= MaxQuantity), DraftProblem.InvalidBatteryCount);
        Require(draft.PurchasePrice is null || IsPrice(draft.PurchasePrice.Value), DraftProblem.InvalidPrice);
        Require(draft.PurchasePrice is null || IsCurrency(draft.PurchaseCurrency), DraftProblem.InvalidCurrency);
        Require(
            new[] { draft.Sale?.Price, draft.Sale?.Fees }.All(amount => amount is null || IsPrice(amount.Value)),
            DraftProblem.InvalidSale);
        Require(
            draft.Sale is null or { Price: null, Fees: null } || IsCurrency(draft.Sale.Currency),
            DraftProblem.InvalidCurrency);
        Require(
            draft.Specs.All(spec => !string.IsNullOrWhiteSpace(spec.Name) && !string.IsNullOrWhiteSpace(spec.Value)),
            DraftProblem.InvalidSpec);
        Require(
            draft.Compatibilities.All(compatibility =>
                !string.IsNullOrWhiteSpace(compatibility.Family) || !string.IsNullOrWhiteSpace(compatibility.Machine)
                || (draft.Kind == HardwareKind.Software && !string.IsNullOrWhiteSpace(compatibility.OperatingSystem))),
            DraftProblem.InvalidCompatibility);
        Require((!draft.HasSccChip && !draft.IsMegaRom) || MsxCartridge.Is(draft), DraftProblem.NotAnMsxCartridge);
        Require(draft.Faults.All(fault => !string.IsNullOrWhiteSpace(fault.Problem)), DraftProblem.InvalidFault);
        Require(draft.Upkeeps.All(upkeep => !string.IsNullOrWhiteSpace(upkeep.Task)), DraftProblem.UpkeepTaskRequired);
        Require(draft.Loans.All(loan => !string.IsNullOrWhiteSpace(loan.Borrower)), DraftProblem.BorrowerRequired);
        Require(
            draft.Loans.All(loan => !(loan.DueOn < loan.LentOn) && !(loan.ReturnedOn < loan.LentOn)),
            DraftProblem.InvalidLoanDates);
        Require(
            draft.Accessories.All(accessory =>
                !string.IsNullOrWhiteSpace(accessory.Name) && accessory.Quantity is >= 1 and <= MaxQuantity),
            DraftProblem.InvalidAccessory);
        Require(
            draft.Storages.All(storage => new[] { storage.Type, storage.Interface, storage.Capacity }.Any(text => !string.IsNullOrWhiteSpace(text))),
            DraftProblem.InvalidStorage);
        Require(
            draft.Estimates.All(estimate => estimate.Low is { } low && IsPrice(low)
                && (estimate.High is null || (IsPrice(estimate.High.Value) && estimate.High >= low))),
            DraftProblem.InvalidEstimate);
        Require(draft.Estimates.All(estimate => IsCurrency(estimate.Currency)), DraftProblem.InvalidCurrency);
        Require(
            draft.Estimates.All(estimate => estimate.Country is { Length: 2 } country && country.All(char.IsAsciiLetterUpper)),
            DraftProblem.InvalidCountry);
        Require(
            new[]
            {
                draft.Specs.Count, draft.Compatibilities.Count, draft.Faults.Count, draft.Accessories.Count, draft.Storages.Count,
                draft.Upkeeps.Count, draft.Loans.Count, draft.Estimates.Count, draft.Attachments.Count,
            }
                .All(count => count <= MaxRows),
            DraftProblem.TooManyRows);
        return problems;
    }

    private static bool IsPrice(decimal value) => value is >= 0 and <= MaxPrice;

    private static bool IsCurrency(string? code) =>
        code?.Trim() is { Length: 3 } trimmed && trimmed.All(char.IsAsciiLetter);
}
