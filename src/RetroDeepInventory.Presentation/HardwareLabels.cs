using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Libellés d'une fiche.</summary>
public static class HardwareLabels
{
    public static string WorkingLabel(WorkingState state) => Texts.Get(state switch
    {
        WorkingState.Working => "Working_Yes",
        WorkingState.PartlyWorking => "Working_Partly",
        WorkingState.NotWorking => "Working_No",
        _ => "Working_Unknown",
    });

    public static string Describe(DraftProblem problem) => problem switch
    {
        DraftProblem.NameRequired => Texts.Get("Problem_NameRequired"),
        DraftProblem.InvalidListName => Texts.Get("Problem_InvalidListName"),
        DraftProblem.TextTooLong => Texts.Get("Problem_TextTooLong"),
        DraftProblem.InvalidYear => Texts.Format("Problem_InvalidYear", HardwareValidator.MinYear, HardwareValidator.MaxYear),
        DraftProblem.InvalidPrice => Texts.Get("Problem_InvalidPrice"),
        DraftProblem.InvalidCurrency => Texts.Get("Problem_InvalidCurrency"),
        DraftProblem.InvalidCountry => Texts.Get("Problem_InvalidCountry"),
        DraftProblem.InvalidEstimate => Texts.Get("Problem_InvalidEstimate"),
        DraftProblem.InvalidMediumCount => Texts.Format("Problem_InvalidMediumCount", HardwareValidator.MaxQuantity),
        DraftProblem.InvalidAccessory => Texts.Get("Problem_InvalidAccessory"),
        DraftProblem.InvalidFault => Texts.Get("Problem_InvalidFault"),
        DraftProblem.UpkeepTaskRequired => Texts.Get("Problem_UpkeepTaskRequired"),
        DraftProblem.BorrowerRequired => Texts.Get("Problem_BorrowerRequired"),
        DraftProblem.InvalidLoanDates => Texts.Get("Problem_InvalidLoanDates"),
        DraftProblem.InvalidSale => Texts.Get("Problem_InvalidSale"),
        DraftProblem.InvalidSpec => Texts.Get("Problem_InvalidSpec"),
        DraftProblem.InvalidCompatibility => Texts.Get("Problem_InvalidCompatibility"),
        DraftProblem.TooManyRows => Texts.Format("Problem_TooManyRows", HardwareValidator.MaxRows),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };
}
