using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Chat;
using RetroDeepInventory.UI.Exchange;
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
    PhotoPreparer photos,
    FillViewModel fill,
    ChatViewModel chat,
    SmartSearchViewModel smartSearch,
    ISavedQueries savedQueries,
    IPlatformServices platform,
    ILogger logger) : ObservableObject
{
    private const int ThumbnailWidth = 320;

    /// <summary>Net sur un grand écran, sans garder une photo de 48 millions de points en mémoire.</summary>
    private const int LargePhotoSide = 2400;
    private const string TableView = "liste";

    /// <summary>Le PDF, la page HTML et le texte contiennent la fiche entière : ils viennent en premier.</summary>
    public static IReadOnlyList<Choice<TableFormat>> RecordFormats { get; } =
        [.. TableFiles.RecordFormats.Select(format => new Choice<TableFormat>(format, TableFiles.LabelOf(format)))];

    /// <summary>Ouvre la page des étiquettes pour une seule fiche.</summary>
    public Func<Guid, Task> CreateLabel { get; init; } = _ => Task.CompletedTask;

    public HardwareKind Kind => kind;

    private HardwareFilter _lastQuery = HardwareFilter.Empty;
    private (QueryField Field, IReadOnlyList<string> Values)? _knownValues;
    private int _searchNumber;
    private bool _isRefreshing;
    private Func<Task>? _confirmedAction;

    /// <summary>Mots à chercher, ou requête si le texte commence par « ? ».</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SmartSearchCommand), nameof(SaveQueryCommand))]
    private string? _searchText;

    /// <summary>Ce qui empêche de lire la requête.</summary>
    [ObservableProperty]
    private string? _queryMessage;

    /// <summary>Nom à donner à la requête affichée.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveQueryCommand))]
    private string? _queryName;

    /// <summary>Résultat de la dernière action sur les requêtes gardées.</summary>
    [ObservableProperty]
    private string? _savedQueryMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSavedQuery))]
    private IReadOnlyList<SavedQueryLine> _savedQueries = [];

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
    [NotifyPropertyChangedFor(nameof(ShowsPane))]
    private bool _showsTable = preferences.Find(ViewKeyOf(kind)) == TableView;

    /// <summary>La fiche de la ligne choisie est ouverte à côté de la vue Liste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPane))]
    private bool _isEditingRow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecordNote))]
    private Choice<TableFormat> _recordFormat = RecordFormats[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRecordHeldBack))]
    private bool _recordWithoutPersonalData;

    [ObservableProperty]
    private string? _count;

    [ObservableProperty]
    private HardwareListItem? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor), nameof(ShowsEditor), nameof(ShowsFill), nameof(CanBrowse), nameof(CanExportRecord), nameof(IsRecordHeldBack))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand), nameof(CreateCommand), nameof(DuplicateCommand), nameof(AskDeleteCommand), nameof(EditRowCommand), nameof(CloseRowCommand))]
    private HardwareEditorViewModel? _editor;

    /// <summary>Photo affichée en grand par-dessus la page, ou <see langword="null"/>.</summary>
    [ObservableProperty]
    private Bitmap? _largePhoto;

    [ObservableProperty]
    private string? _largePhotoTitle;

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

    /// <summary>Exemples de requêtes, à essayer d'un clic.</summary>
    public IReadOnlyList<string> QueryExamples { get; } = QueryLabels.ExamplesFor(kind);

    public bool HasNoSavedQuery => SavedQueries.Count == 0;

    public IReadOnlyList<QueryFieldHelp> QueryFields { get; } = QueryLabels.FieldsFor(kind);

    public HardwareTableViewModel Table => field ??= Watch(new HardwareTableViewModel(kind, tables, preferences));

    /// <summary>La fiche est toujours là dans la vue Fiches, et seulement à la demande dans la vue Liste.</summary>
    public bool ShowsPane => !ShowsTable || IsEditingRow;

    /// <summary>L'export lit la base : la fiche doit d'abord être enregistrée.</summary>
    public bool CanExportRecord => Editor is { IsNew: false, IsDirty: false };

    /// <summary>Sans les données personnelles, il ne reste rien d'une fiche personnelle.</summary>
    public bool IsRecordHeldBack => RecordWithoutPersonalData && Editor is { IsPersonal: true };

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

    /// <summary>Aucune recherche ne remplit la fiche d'un ouvrage.</summary>
    public bool ShowsFill => ShowsEditor && FactFields.For(kind).Count > 0;

    public bool HasUnsavedChanges => Editor is { IsDirty: true };

    /// <summary>Une fiche modifiée doit être enregistrée ou annulée avant d'en ouvrir une autre.</summary>
    public bool CanBrowse => !HasUnsavedChanges;

    /// <summary>L'application lit elle-même une requête : l'IA n'a rien à y comprendre.</summary>
    private bool CanAskAi => !CollectionQuery.IsQuery(SearchText);

    private bool CanSaveQuery => CollectionQuery.IsQuery(SearchText) && !string.IsNullOrWhiteSpace(QueryName);

    private bool CanEditRow => CanBrowse && Table.Selected is not null;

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

    /// <summary>Montre un changement fait ailleurs, par exemple dans le navigateur. Une saisie en cours n'est jamais remplacée.</summary>
    public Task FollowAsync() => GuardAsync(async () =>
    {
        await LoadListAsync(Editor?.Id);
        if (Editor is not { IsDirty: false, Id: { } id } shown)
        {
            return;
        }

        var current = await service.GetAsync(id);
        if (current?.Version == shown.Version)
        {
            return;
        }

        var editor = current is null ? null : await CreateEditorAsync(current);

        // La personne a pu commencer à écrire ou ouvrir une autre fiche entre-temps.
        if (Editor != shown || shown.IsDirty)
        {
            return;
        }

        Editor = editor;
        Message = Texts.Get(editor is null ? "Hardware_Missing" : "Hardware_ChangedElsewhere");
        if (editor is not null)
        {
            await LoadThumbnailsAsync(editor, editor.Photos);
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
        IsEditingRow = false;
        preferences.Save(ViewKeyOf(kind), value ? TableView : "fiches");
        await LoadListAsync(Editor?.Id);
    });

    [RelayCommand(CanExecute = nameof(CanAskAi), AllowConcurrentExecutions = true)]
    private Task SmartSearchAsync() => SmartSearch.SearchCommand.ExecuteAsync(SearchText);

    [RelayCommand]
    private void TryQuery(string example) => SearchText = example;

    /// <summary>Relit les requêtes gardées : une autre page ou le navigateur a pu les changer.</summary>
    [RelayCommand]
    private Task OpenSavedQueriesAsync() => GuardAsync(async () =>
    {
        SavedQueryMessage = null;
        await LoadSavedQueriesAsync();
    });

    [RelayCommand(CanExecute = nameof(CanSaveQuery))]
    private Task SaveQueryAsync() => GuardAsync(async () =>
    {
        try
        {
            var name = QueryName!;
            var outcome = await savedQueries.SaveAsync(name, CollectionQuery.Read(SearchText!, kind, QueryLabels.Words));
            SavedQueryMessage = QueryLabels.Describe(outcome, name);
            if (outcome is SavedQueryOutcome.Added or SavedQueryOutcome.Replaced)
            {
                QueryName = null;
                await LoadSavedQueriesAsync();
            }
        }
        catch (QueryException refused)
        {
            SavedQueryMessage = QueryLabels.Describe(refused, kind);
        }
    });

    [RelayCommand]
    private Task DeleteQueryAsync(SavedQueryLine line) => GuardAsync(async () =>
    {
        await savedQueries.DeleteAsync(line.Id);
        await LoadSavedQueriesAsync();
        SavedQueryMessage = Texts.Format("Query_Deleted", line.Name);
    });

    private async Task LoadSavedQueriesAsync() => SavedQueries = QueryLabels.LinesOf(await savedQueries.ListAsync(), kind);

    /// <summary>Champs, mots du langage ou valeurs de la collection qui conviennent à l'endroit du curseur.</summary>
    public async Task<(QueryCaret Caret, IReadOnlyList<QuerySuggestion> Choices)?> SuggestAsync(string? text, int caret)
    {
        if (QuerySuggester.Locate(text, caret, QueryLabels.Words) is not { } place)
        {
            _knownValues = null;
            return null;
        }

        IReadOnlyList<string> values = [];
        if (place.Field is { Type: QueryFieldType.Text } wanted)
        {
            // Une seule lecture de la base pendant l'écriture d'une valeur.
            if (_knownValues is not { } known || known.Field != wanted)
            {
                _knownValues = known = (wanted, await service.ListValuesAsync(kind, wanted));
            }

            values = known.Values;
        }
        else
        {
            _knownValues = null;
        }

        return (place, QuerySuggester.Suggest(place, kind, QueryLabels.Words, values));
    }

    /// <summary>Ouvre la fiche de la ligne choisie, sans quitter la vue Liste.</summary>
    [RelayCommand(CanExecute = nameof(CanEditRow))]
    private Task EditRowAsync() => GuardAsync(async () =>
    {
        if (Table.Selected is not { } row)
        {
            return;
        }

        Message = null;
        await OpenAsync(row.Id);
        IsEditingRow = HasEditor;
    });

    [RelayCommand(CanExecute = nameof(CanBrowse))]
    private void CloseRow() => IsEditingRow = false;

    /// <summary>Ouvre une fiche depuis un autre écran. Une fiche modifiée reste ouverte.</summary>
    public Task ShowAsync(Guid id) => HasUnsavedChanges ? Task.CompletedTask : GuardAsync(async () =>
    {
        Message = null;
        ShowsTable = false;
        await LoadListAsync(id);
        await OpenAsync(id);
    });

    [RelayCommand]
    private Task CreateRecordLabelAsync() => GuardAsync(() => CanExportRecord ? CreateLabel(Editor!.Id!.Value) : Task.CompletedTask);

    [RelayCommand]
    private Task ExportRecordAsync() => GuardAsync(async () =>
    {
        if (!CanExportRecord || IsRecordHeldBack || Editor is not { Id: { } id } editor)
        {
            return;
        }

        Message = null;
        try
        {
            await using var destination = await platform.CreateFileAsync(TableFiles.NameOf(editor.Name, RecordFormat.Value));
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
        IsEditingRow &= newValue is not null;
        fill.Follow(newValue);
        chat.Follow(newValue);
        oldValue?.PropertyChanged -= OnEditorPropertyChanged;
        newValue?.PropertyChanged += OnEditorPropertyChanged;
    }

    private HardwareTableViewModel Watch(HardwareTableViewModel watched)
    {
        watched.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName != nameof(HardwareTableViewModel.Selected))
            {
                return;
            }

            EditRowCommand.NotifyCanExecuteChanged();

            // Fiche ouverte à côté : elle suit la ligne choisie.
            if (IsEditingRow && CanEditRow && watched.Selected!.Id != Editor?.Id)
            {
                EditRowCommand.Execute(null);
            }
        };
        return watched;
    }

    private ChatViewModel Watch(ChatViewModel watched)
    {
        watched.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(ChatViewModel.IsOpen))
            {
                OnPropertyChanged(nameof(ShowsEditor));
                OnPropertyChanged(nameof(ShowsFill));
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
        if (change.PropertyName == nameof(HardwareEditorViewModel.IsPersonal))
        {
            OnPropertyChanged(nameof(IsRecordHeldBack));
        }

        if (change.PropertyName == nameof(HardwareEditorViewModel.IsDirty))
        {
            OnPropertyChanged(nameof(CanBrowse));
            OnPropertyChanged(nameof(CanExportRecord));
            SaveCommand.NotifyCanExecuteChanged();
            EditRowCommand.NotifyCanExecuteChanged();
            CloseRowCommand.NotifyCanExecuteChanged();
            CancelCommand.NotifyCanExecuteChanged();
            CreateCommand.NotifyCanExecuteChanged();
            DuplicateCommand.NotifyCanExecuteChanged();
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

    /// <summary>Ouvre une copie de la fiche. Elle n'entre dans la collection qu'une fois enregistrée.</summary>
    [RelayCommand(CanExecute = nameof(CanExportRecord))]
    private Task DuplicateAsync() => GuardAsync(async () =>
    {
        if (Editor is not { } source)
        {
            return;
        }

        var copy = await CreateEditorAsync(source.ToDraft().Duplicate());

        // La personne a pu commencer à écrire ou ouvrir une autre fiche entre-temps.
        if (Editor != source || source.IsDirty)
        {
            return;
        }

        Selected = null;
        Editor = copy;
        Message = Texts.Get("Hardware_Duplicated");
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
                string.Join(' ', result.ToConfirm.Select(HardwareLabels.Describe)),
                Texts.Get("Hardware_CreateAndSave"),
                () => SaveAsync(createMissingEntries: true));
        }
        else if (result.IsMissing)
        {
            Message = Texts.Get("Hardware_Missing");
        }
        else if (result.IsOutdated)
        {
            Message = Texts.Get("Hardware_Outdated");
        }
        else if (result.RejectedFile is { } file)
        {
            Message = HardwareLabels.Describe(file.Problem, file.FileName);
        }
        else
        {
            Message = string.Join('\n', result.Problems.Select(HardwareLabels.Describe));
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

    /// <summary>Photo de la fiche en grand, même pas encore enregistrée.</summary>
    [RelayCommand]
    private Task EnlargePhotoAsync(AttachmentRow row) => EnlargeAsync(
        string.IsNullOrWhiteSpace(row.Caption) ? row.FileName : row.Caption,
        () => photos.PrepareAsync(Editor?.Id, row.ToDraft(), LargePhotoSide));

    /// <summary>Photo principale d'une ligne de la vue Liste, en grand.</summary>
    [RelayCommand]
    private Task EnlargeRowPhotoAsync(TableRow row) => row.MainPhoto is null
        ? Task.CompletedTask
        : EnlargeAsync(TableCells.Write(row.Cells[TableColumn.Name]), () => Table.ReadLargePhotoAsync(row, LargePhotoSide));

    [RelayCommand]
    private void CloseLargePhoto() => LargePhoto = null;

    private async Task EnlargeAsync(string? title, Func<Task<byte[]?>> read)
    {
        Message = null;
        try
        {
            if (await read() is { } content)
            {
                using var source = new MemoryStream(content);
                LargePhotoTitle = title;
                LargePhoto = new Bitmap(source);
                return;
            }
        }
#pragma warning disable CA1031 // Une image illisible ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogUnreadablePhoto(logger, exception);
        }

        Message = Texts.Get("Photo_Unreadable");
    }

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
        var filter = (SmartSearch.Filter ?? ReadSearch()) with { UpkeepDueOn = ShowsDueUpkeep ? today : null };
        var includesSold = ShowsSold || filter.IncludesSold;
        var found = await service.FindAsync(kind, filter);
        var due = kind is HardwareKind.Software or HardwareKind.Work ? 0 : (await service.FindAsync(kind, new HardwareFilter { UpkeepDueOn = today })).Count;
        if (number != _searchNumber)
        {
            return;
        }

        DueUpkeepCount = due;
        var items = found.Where(item => includesSold || !item.IsSold).Select(item =>
            new HardwareListItem(item.Id, TitleOf(item, kind), string.Join(" · ", new[]
            {
                item.IsSold ? Texts.Get("Hardware_Sold") : null,
                item.LentTo is null ? null : Texts.Format("Hardware_LentTo", item.LentTo),
                item.DueUpkeep is null ? null : Texts.Format("Upkeep_Next", item.DueUpkeep),
                item.Category,
                item.Edition,
                item.Genre,
                item.WorksWith,
                item.Medium,
                item.Condition,
                item.Working == WorkingState.Unknown
                    ? null
                    : HardwareEditorViewModel.WorkingStates.First(state => state.Value == item.Working).Label,
            }.Where(text => !string.IsNullOrEmpty(text))))).ToList();
        _isRefreshing = true;

        // Une liste identique reste en place : elle garde sa position.
        if (!Items.SequenceEqual(items))
        {
            Items.Clear();
            foreach (var item in items)
            {
                Items.Add(item);
            }
        }

        Selected = Items.FirstOrDefault(item => item.Id == selectId);
        _isRefreshing = false;
        Count = Texts.Format(kind switch
        {
            HardwareKind.Machine => "Machines_Count",
            HardwareKind.Peripheral => "Peripherals_Count",
            HardwareKind.Work => "Works_Count",
            _ => "Software_Count",
        }, Items.Count);
        if (ShowsTable)
        {
            // La fiche ouverte à côté peut être une copie qui vient d'être enregistrée : sa ligne devient la ligne choisie.
            await Table.LoadAsync(filter, includesSold, IsEditingRow ? selectId : null);
        }
    }

    /// <summary>Une requête encore incomplète laisse le résultat de la précédente à l'écran.</summary>
    private HardwareFilter ReadSearch()
    {
        QueryMessage = null;
        if (!CollectionQuery.IsQuery(SearchText))
        {
            _lastQuery = HardwareFilter.Empty;
            return new HardwareFilter { Words = SearchText };
        }

        try
        {
            return _lastQuery = CollectionQuery.Read(SearchText!, kind, QueryLabels.Words);
        }
        catch (QueryException refused)
        {
            var message = QueryLabels.Describe(refused, kind);
            QueryMessage = _lastQuery == HardwareFilter.Empty ? message : $"{message} {Texts.Get("Query_Kept")}";
            return _lastQuery;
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
        await FindCompatibleAsync(draft, HardwareKind.Software),
        await FindCompatibleAsync(draft, HardwareKind.Work));

    private async Task<IReadOnlyList<string>> FindCompatibleAsync(HardwareDraft draft, HardwareKind wanted) =>
        kind == HardwareKind.Machine && draft.Id is { } id
            ? [.. (await service.FindCompatibleAsync(id, wanted)).Select(item =>
                item.Edition is null ? TitleOf(item, wanted) : $"{TitleOf(item, wanted)} · {item.Edition}")]
            : [];

    private async Task LoadThumbnailsAsync(HardwareEditorViewModel editor, IEnumerable<AttachmentRow> rows)
    {
        foreach (var row in rows.Where(row => row.Kind == AttachmentKind.Photo).ToList())
        {
            try
            {
                var path = row.IsSaved && editor.Id is { } id ? await service.FindAttachmentPathAsync(id, row.Id) : null;
                await using var content = row.NewFile is { } file
                    ? await service.OpenNewFileAsync(file)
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

    /// <summary>Un logiciel ou un ouvrage est connu par son seul nom, sans son éditeur.</summary>
    private static string TitleOf(HardwareSummary item, HardwareKind kind) =>
        kind is HardwareKind.Software or HardwareKind.Work || item.Manufacturer is null || item.Name.Contains(item.Manufacturer, StringComparison.CurrentCultureIgnoreCase)
            ? item.Name
            : $"{item.Manufacturer} {item.Name}";

    [LoggerMessage(LogLevel.Error, "Échec d'une action sur une fiche")]
    private static partial void LogFailure(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Photo illisible")]
    private static partial void LogUnreadablePhoto(ILogger logger, Exception exception);
}
