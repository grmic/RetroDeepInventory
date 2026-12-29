using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.UI.Chat;
using RetroDeepInventory.UI.Exchange;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Lookup;
using RetroDeepInventory.UI.Platform;
using RetroDeepInventory.UI.Search;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>Ligne de la liste, prête à afficher.</summary>
public sealed record HardwareListItem(Guid Id, string Title, string Details);

/// <summary>Page des machines, des périphériques ou des logiciels : liste, recherche et fiche.</summary>
public sealed partial class HardwarePageViewModel(
    HardwareKind kind,
    IHardwareService service,
    IReferenceListService<Condition> conditions,
    ITableExchange tables,
    IPreferences preferences,
    FillViewModel fill,
    ChatViewModel chat,
    SmartSearchViewModel smartSearch,
    IPlatformServices platform,
    ILogger logger) : ObservableObject
{
    private const int ThumbnailWidth = 320;
    private const string TableView = "liste";

    /// <summary>Le PDF, la page HTML et le texte contiennent la fiche entière : ils viennent en premier.</summary>
    public static IReadOnlyList<Choice<TableFormat>> RecordFormats { get; } =
        [new(TableFormat.Pdf, Texts.Get("Record_Pdf")), .. TablesViewModel.Formats.OrderBy(format => format.Value switch
        {
            TableFormat.Html => 0,
            TableFormat.Text => 1,
            _ => 2,
        })];

    private int _searchNumber;
    private bool _isRefreshing;
    private Func<Task>? _confirmedAction;

    [ObservableProperty]
    private string? _searchText;

    /// <summary>Les appareils vendus sont gardés, mais ne comptent plus dans la collection.</summary>
    [ObservableProperty]
    private bool _showsSold;

    /// <summary>Seulement les objets dont un entretien est à faire aujourd'hui ou en retard.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpkeepFilter))]
    private bool _showsDueUpkeep;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpkeepFilter), nameof(DueUpkeepLabel))]
    private int _dueUpkeepCount;

    /// <summary>Vue Liste à la place des fiches.</summary>
    [ObservableProperty]
    private bool _showsTable = preferences.Find(ViewKeyOf(kind)) == TableView;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecordNote))]
    private Choice<TableFormat> _recordFormat = RecordFormats[0];

    [ObservableProperty]
    private bool _recordWithoutPersonalData;

    [ObservableProperty]
    private string? _count;

    [ObservableProperty]
    private HardwareListItem? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor), nameof(ShowsEditor), nameof(CanBrowse), nameof(CanExportRecord))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand), nameof(CreateCommand), nameof(AskDeleteCommand))]
    private HardwareEditorViewModel? _editor;

    [ObservableProperty]
    private string? _question;

    [ObservableProperty]
    private string? _confirmLabel;

    [ObservableProperty]
    private string? _message;

    public ObservableCollection<HardwareListItem> Items { get; } = [];

    /// <summary>Le rappel n'apparaît que s'il y a quelque chose à faire.</summary>
    public bool HasUpkeepFilter => ShowsDueUpkeep || DueUpkeepCount > 0;

    public string DueUpkeepLabel => Texts.Format("Upkeep_Due", DueUpkeepCount);

    public FillViewModel Fill => fill;

    public ChatViewModel Chat => field ??= Watch(chat);

    public SmartSearchViewModel SmartSearch => field ??= Watch(smartSearch);

    public HardwareTableViewModel Table { get; } = new(kind, tables, preferences);

    /// <summary>L'export lit la base : la fiche doit d'abord être enregistrée.</summary>
    public bool CanExportRecord => Editor is { IsNew: false, IsDirty: false };

    /// <summary>Ce que le format choisi contient.</summary>
    public string RecordNote => Texts.Get(RecordFormat.Value switch
    {
        TableFormat.Pdf => "Record_PdfNote",
        TableFormat.Html => "Record_HtmlNote",
        TableFormat.Text => "Record_TextNote",
        _ => "Record_TableNote",
    });

    public bool HasEditor => Editor is not null;

    /// <summary>La conversation prend la place de la fiche.</summary>
    public bool ShowsEditor => HasEditor && !chat.IsOpen;

    public bool HasUnsavedChanges => Editor is { IsDirty: true };

    /// <summary>Une fiche modifiée doit être enregistrée ou annulée avant d'en ouvrir une autre.</summary>
    public bool CanBrowse => !HasUnsavedChanges;

    private bool CanCancel => Editor is { IsDirty: true } or { IsNew: true };

    private bool CanDelete => Editor is { IsNew: false };

    /// <summary>Repart de la base après le remplacement de la collection.</summary>
    public Task ResetAsync()
    {
        SmartSearch.CloseCommand.Execute(null);
        Editor = null;
        Message = null;
        return RefreshAsync();
    }

    public Task RefreshAsync() => HasUnsavedChanges ? Task.CompletedTask : GuardAsync(async () =>
    {
        await LoadListAsync(Editor?.Id);
        if (Selected is { } selected)
        {
            await OpenAsync(selected.Id);
        }
    });

    partial void OnSearchTextChanged(string? value)
    {
        SmartSearch.CloseCommand.Execute(null);
        _ = GuardAsync(() => LoadListAsync(Editor?.Id));
    }

    partial void OnShowsSoldChanged(bool value) => _ = GuardAsync(() => LoadListAsync(Editor?.Id));

    partial void OnShowsDueUpkeepChanged(bool value) => _ = GuardAsync(() => LoadListAsync(Editor?.Id));

    partial void OnShowsTableChanged(bool value) => _ = GuardAsync(async () =>
    {
        preferences.Save(ViewKeyOf(kind), value ? TableView : "fiches");
        await LoadListAsync(Editor?.Id);
    });

    [RelayCommand]
    private Task OpenRowAsync(TableRow row) => GuardAsync(async () =>
    {
        Message = null;
        ShowsTable = false;
        await LoadListAsync(row.Id);
        await OpenAsync(row.Id);
    });

    [RelayCommand]
    private Task ExportRecordAsync() => GuardAsync(async () =>
    {
        if (!CanExportRecord || Editor is not { Id: { } id } editor)
        {
            return;
        }

        Message = null;
        var name = string.Join('_', (editor.Name ?? string.Empty).Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
        try
        {
            await using var destination = await platform.CreateFileAsync($"{name}.{TablesViewModel.ExtensionOf(RecordFormat.Value)}");
            if (destination is not null)
            {
                await tables.WriteRecordAsync(destination, new RecordRequest(
                    id, RecordFormat.Value, RecordWithoutPersonalData, TableLabels.For(kind), TableLabels.ForRecord(kind)));
                Message = Texts.Get("Export_Done");
            }
        }
#pragma warning disable CA1031 // Un disque plein ou un dossier protégé ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Export_Failed");
        }
    });

    partial void OnSelectedChanged(HardwareListItem? value)
    {
        if (!_isRefreshing && value is not null && value.Id != Editor?.Id)
        {
            Message = null;
            _ = GuardAsync(() => OpenAsync(value.Id));
        }
    }

    partial void OnEditorChanged(HardwareEditorViewModel? oldValue, HardwareEditorViewModel? newValue)
    {
        CancelQuestion();
        fill.Follow(newValue);
        chat.Follow(newValue);
        oldValue?.PropertyChanged -= OnEditorPropertyChanged;
        newValue?.PropertyChanged += OnEditorPropertyChanged;
    }

    private ChatViewModel Watch(ChatViewModel watched)
    {
        watched.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(ChatViewModel.IsOpen))
            {
                OnPropertyChanged(nameof(ShowsEditor));
            }
        };
        return watched;
    }

    private SmartSearchViewModel Watch(SmartSearchViewModel watched)
    {
        watched.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(SmartSearchViewModel.Filter))
            {
                _ = GuardAsync(() => LoadListAsync(Editor?.Id));
            }
        };
        return watched;
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(HardwareEditorViewModel.IsDirty))
        {
            OnPropertyChanged(nameof(CanBrowse));
            OnPropertyChanged(nameof(CanExportRecord));
            SaveCommand.NotifyCanExecuteChanged();
            CancelCommand.NotifyCanExecuteChanged();
            CreateCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowse))]
    private Task CreateAsync() => GuardAsync(async () =>
    {
        Message = null;
        ShowsTable = false;
        Selected = null;
        Editor = await CreateEditorAsync(new HardwareDraft { Kind = kind });
    });

    [RelayCommand(CanExecute = nameof(HasUnsavedChanges))]
    private Task SaveAsync() => SaveAsync(createMissingEntries: false);

    private Task SaveAsync(bool createMissingEntries) => GuardAsync(async () =>
    {
        var result = await service.SaveAsync(Editor!.ToDraft(), createMissingEntries);
        if (result.Id is { } id)
        {
            await OpenAsync(id);
            await LoadListAsync(id);
            Message = Texts.Get(Editor is { IsSold: true } && !ShowsSold ? "Hardware_SavedAsSold" : "Hardware_Saved");
        }
        else if (result.ToConfirm.Count > 0)
        {
            Ask(
                string.Join(' ', result.ToConfirm.Select(entry => Texts.Format(
                    entry.List switch
                    {
                        NewEntryList.Family => "Hardware_NewFamily",
                        NewEntryList.Category => "Hardware_NewCategory",
                        NewEntryList.SoftwareType => "Hardware_NewSoftwareType",
                        NewEntryList.SoftwareGenre => "Hardware_NewSoftwareGenre",
                        _ => "Hardware_NewPeripheralType",
                    },
                    entry.Name))),
                Texts.Get("Hardware_CreateAndSave"),
                () => SaveAsync(createMissingEntries: true));
        }
        else if (result.IsMissing)
        {
            Message = Texts.Get("Hardware_Missing");
        }
        else if (result.RejectedFile is { } file)
        {
            Message = Texts.Format(file.Problem switch
            {
                AttachmentProblem.UnsupportedType => "File_UnsupportedType",
                AttachmentProblem.ContentMismatch => "File_ContentMismatch",
                AttachmentProblem.Empty => "File_Empty",
                _ => "File_TooLarge",
            }, file.FileName);
        }
        else
        {
            Message = string.Join('\n', result.Problems.Select(Describe));
        }
    });

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private Task CancelAsync() => GuardAsync(async () =>
    {
        Message = null;
        if (Editor?.Id is { } id)
        {
            await OpenAsync(id);
        }
        else
        {
            Editor = null;
        }
    });

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void AskDelete()
    {
        var id = Editor!.Id!.Value;
        Ask(Texts.Get("Hardware_ConfirmDelete"), Texts.Get("Common_Delete"), () => GuardAsync(async () =>
        {
            await service.DeleteAsync(id);
            Editor = null;
            await LoadListAsync(null);
            Message = Texts.Get("Hardware_Deleted");
        }));
    }

    [RelayCommand]
    private Task ConfirmAsync()
    {
        var action = _confirmedAction;
        CancelQuestion();
        return action?.Invoke() ?? Task.CompletedTask;
    }

    [RelayCommand]
    private void CancelQuestion()
    {
        Question = null;
        _confirmedAction = null;
    }

    [RelayCommand]
    private Task AddPhotosAsync() => AddFilesAsync(AttachmentKind.Photo);

    [RelayCommand]
    private Task AddDocumentsAsync() => AddFilesAsync(AttachmentKind.Document);

    private Task AddFilesAsync(AttachmentKind fileKind) => GuardAsync(async () =>
    {
        if (Editor is not { } editor)
        {
            return;
        }

        var rows = (await platform.PickFilesAsync(fileKind))
            .Select(file => new AttachmentRow(new AttachmentDraft(Guid.CreateVersion7(), fileKind, file.FileName, false, null, file)))
            .ToList();
        editor.AddFiles(fileKind, rows);
        await LoadThumbnailsAsync(editor, rows);
    });

    [RelayCommand]
    private Task OpenAttachmentAsync(AttachmentRow row) => GuardAsync(async () =>
    {
        var path = Editor?.Id is { } id ? await service.FindAttachmentPathAsync(id, row.Id) : null;
        if (path is null)
        {
            Message = Texts.Format("File_Missing", row.FileName);
            return;
        }

        await platform.OpenFileAsync(path);
    });

    [RelayCommand]
    private Task SearchPricesAsync(SearchSite site) => GuardAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Editor?.SearchWords))
        {
            Message = Texts.Get("Problem_NameRequired");
            return;
        }

        await platform.OpenPageAsync(site.UrlFor(Editor.SearchWords));
    });

    private void Ask(string question, string confirmLabel, Func<Task> action)
    {
        Message = null;
        ConfirmLabel = confirmLabel;
        _confirmedAction = action;
        Question = question;
    }

    private async Task LoadListAsync(Guid? selectId)
    {
        // Une recherche lente ne doit pas remplacer le résultat d'une plus récente.
        var number = ++_searchNumber;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var filter = (SmartSearch.Filter ?? new HardwareFilter { Words = SearchText }) with { UpkeepDueOn = ShowsDueUpkeep ? today : null };
        var includesSold = ShowsSold || filter.IsSold == true;
        var found = await service.FindAsync(kind, filter);
        var due = kind == HardwareKind.Software ? 0 : (await service.FindAsync(kind, new HardwareFilter { UpkeepDueOn = today })).Count;
        if (number != _searchNumber)
        {
            return;
        }

        DueUpkeepCount = due;
        _isRefreshing = true;
        Items.Clear();
        foreach (var item in found.Where(item => includesSold || !item.IsSold))
        {
            Items.Add(new HardwareListItem(item.Id, TitleOf(item, kind), string.Join(" · ", new[]
            {
                item.IsSold ? Texts.Get("Hardware_Sold") : null,
                item.LentTo is null ? null : Texts.Format("Hardware_LentTo", item.LentTo),
                item.DueUpkeep is null ? null : Texts.Format("Upkeep_Next", item.DueUpkeep),
                item.Category,
                item.Genre,
                item.WorksWith,
                item.Medium,
                item.Condition,
                item.Working == WorkingState.Unknown
                    ? null
                    : HardwareEditorViewModel.WorkingStates.First(state => state.Value == item.Working).Label,
            }.Where(text => !string.IsNullOrEmpty(text)))));
        }

        Selected = Items.FirstOrDefault(item => item.Id == selectId);
        _isRefreshing = false;
        Count = Texts.Format(kind switch
        {
            HardwareKind.Machine => "Machines_Count",
            HardwareKind.Peripheral => "Peripherals_Count",
            _ => "Software_Count",
        }, Items.Count);
        if (ShowsTable)
        {
            await Table.LoadAsync(filter, includesSold);
        }
    }

    private static string ViewKeyOf(HardwareKind kind) => $"vue.{kind}";

    private async Task OpenAsync(Guid id)
    {
        if (await service.GetAsync(id) is not { } draft)
        {
            Editor = null;
            Message = Texts.Get("Hardware_Missing");
            return;
        }

        var editor = await CreateEditorAsync(draft);
        Editor = editor;
        await LoadThumbnailsAsync(editor, editor.Photos);
    }

    private async Task<HardwareEditorViewModel> CreateEditorAsync(HardwareDraft draft) => new(
        draft,
        await service.GetSuggestionsAsync(),
        await service.GetKnownModelsAsync(kind),
        await conditions.ListAsync(),
        kind != HardwareKind.Machine ? await service.GetKnownModelsAsync(HardwareKind.Machine) : [],
        await FindCompatibleAsync(draft, HardwareKind.Peripheral),
        await FindCompatibleAsync(draft, HardwareKind.Software));

    private async Task<IReadOnlyList<string>> FindCompatibleAsync(HardwareDraft draft, HardwareKind wanted) =>
        kind == HardwareKind.Machine && draft.Id is { } id
            ? [.. (await service.FindCompatibleAsync(id, wanted)).Select(item => TitleOf(item, wanted))]
            : [];

    private async Task LoadThumbnailsAsync(HardwareEditorViewModel editor, IEnumerable<AttachmentRow> rows)
    {
        foreach (var row in rows.Where(row => row.Kind == AttachmentKind.Photo).ToList())
        {
            try
            {
                var path = row.IsSaved && editor.Id is { } id ? await service.FindAttachmentPathAsync(id, row.Id) : null;
                await using var content = row.NewFile is { } file
                    ? await file.OpenAsync()
                    : path is null ? null : File.OpenRead(path);
                if (content is not null)
                {
                    row.Thumbnail = await Task.Run(() => Bitmap.DecodeToWidth(content, ThumbnailWidth));
                }
            }
#pragma warning disable CA1031 // Une image illisible laisse seulement sa vignette vide.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogUnreadablePhoto(logger, exception);
            }
        }
    }

    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // Une erreur de disque ou de base ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Error_Storage");
        }
    }

    /// <summary>Un logiciel est connu par son seul nom, sans son éditeur.</summary>
    private static string TitleOf(HardwareSummary item, HardwareKind kind) =>
        kind == HardwareKind.Software || item.Manufacturer is null || item.Name.Contains(item.Manufacturer, StringComparison.CurrentCultureIgnoreCase)
            ? item.Name
            : $"{item.Manufacturer} {item.Name}";

    internal static string Describe(DraftProblem problem) => problem switch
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

    [LoggerMessage(LogLevel.Error, "Échec d'une action sur une fiche")]
    private static partial void LogFailure(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Photo illisible")]
    private static partial void LogUnreadablePhoto(ILogger logger, Exception exception);
}
