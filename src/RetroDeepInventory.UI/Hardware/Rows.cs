using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.UI.Hardware;

public sealed partial class SpecRow : ObservableObject
{
    [ObservableProperty]
    private string? _name;

    [ObservableProperty]
    private string? _value;
}

public sealed partial class CompatibilityRow : ObservableObject
{
    [ObservableProperty]
    private string? _family;

    [ObservableProperty]
    private string? _machine;

    [ObservableProperty]
    private string? _operatingSystem;

    [ObservableProperty]
    private string? _note;

    /// <summary>Donne la famille d'une machine connue, pour ne pas la ressaisir.</summary>
    public Func<string?, string?>? FindFamily { get; init; }

    partial void OnMachineChanged(string? value)
    {
        if (string.IsNullOrWhiteSpace(Family) && FindFamily?.Invoke(value) is { } family)
        {
            Family = family;
        }
    }
}

public sealed partial class FaultRow : ObservableObject
{
    [ObservableProperty]
    private DateTime? _date = DateTime.Today;

    [ObservableProperty]
    private string? _problem;

    [ObservableProperty]
    private string? _attempts;

    [ObservableProperty]
    private string? _solution;

    [ObservableProperty]
    private bool _isResolved;
}

public sealed partial class UpkeepRow : ObservableObject
{
    [ObservableProperty]
    private string? _task;

    [ObservableProperty]
    private DateTime? _plannedOn;

    [ObservableProperty]
    private bool _isDone;

    [ObservableProperty]
    private DateTime? _doneOn;

    [ObservableProperty]
    private string? _note;

    partial void OnIsDoneChanged(bool value) => DoneOn ??= value ? DateTime.Today : null;
}

public sealed partial class LoanRow : ObservableObject
{
    [ObservableProperty]
    private string? _borrower;

    [ObservableProperty]
    private string? _contact;

    [ObservableProperty]
    private string? _purpose;

    [ObservableProperty]
    private string? _place;

    [ObservableProperty]
    private DateTime? _lentOn = DateTime.Today;

    [ObservableProperty]
    private DateTime? _dueOn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReturned))]
    private DateTime? _returnedOn;

    [ObservableProperty]
    private Choice<Guid?>? _conditionBefore;

    [ObservableProperty]
    private Choice<Guid?>? _conditionAfter;

    [ObservableProperty]
    private string? _note;

    public bool IsReturned => ReturnedOn is not null;
}

public sealed partial class StorageRow : ObservableObject
{
    [ObservableProperty]
    private string? _type;

    [ObservableProperty]
    private string? _interface;

    [ObservableProperty]
    private string? _capacity;
}

public sealed partial class AccessoryRow : ObservableObject
{
    [ObservableProperty]
    private string? _name;

    [ObservableProperty]
    private string? _function;

    [ObservableProperty]
    private string? _characteristics;

    [ObservableProperty]
    private string? _usedWith;

    [ObservableProperty]
    private decimal? _quantity = 1;

    [ObservableProperty]
    private bool _isPresent = true;

    [ObservableProperty]
    private Choice<Guid?>? _condition;

    [ObservableProperty]
    private string? _note;
}

public sealed partial class EstimateRow : ObservableObject
{
    [ObservableProperty]
    private DateTime? _date = DateTime.Today;

    [ObservableProperty]
    private decimal? _low;

    [ObservableProperty]
    private decimal? _high;

    [ObservableProperty]
    private string? _currency;

    [ObservableProperty]
    private Choice<string>? _country;

    [ObservableProperty]
    private string? _source;

    /// <summary>La saisie d'un pays propose sa monnaie. Désactivé pendant le chargement.</summary>
    public bool FollowsCountry { get; set; }

    /// <summary>Remarque conservée telle quelle.</summary>
    public string? Note { get; init; }

    partial void OnCountryChanged(Choice<string>? value)
    {
        if (FollowsCountry && value is not null)
        {
            Currency = Markets.Find(value.Value).Currency;
        }
    }
}

public sealed partial class AttachmentRow(AttachmentDraft draft) : ObservableObject
{
    [ObservableProperty]
    private string? _caption = draft.Caption;

    [ObservableProperty]
    private bool _isMain = draft.IsMain;

    [ObservableProperty]
    private Bitmap? _thumbnail;

    public Guid Id => draft.Id;

    public string FileName => draft.FileName;

    public AttachmentKind Kind => draft.Kind;

    public AttachmentSource? NewFile => draft.NewFile;

    /// <summary>Une pièce pas encore enregistrée ne peut pas être ouverte.</summary>
    public bool IsSaved => draft.NewFile is null;

    public AttachmentDraft ToDraft() => draft with { Caption = string.IsNullOrWhiteSpace(Caption) ? null : Caption, IsMain = IsMain };
}
