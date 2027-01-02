using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Exchange;

public sealed partial class ColumnRow(TableColumn column, string label) : ObservableObject
{
    [ObservableProperty]
    private bool _isChosen = true;

    public TableColumn Column => column;

    public string Label => label;

    public bool IsPersonal { get; } = TableColumns.GroupOf(column) is not null;
}

/// <summary>Colonnes d'un tableau. Le titre est affiché seulement si plusieurs tableaux sont exportés ensemble.</summary>
public sealed record ColumnGroup(HardwareKind Kind, string? Title, IReadOnlyList<ColumnRow> Rows);

/// <summary>Export d'un tableau, ou de tous dans un seul fichier, et import d'un CSV.</summary>
public sealed partial class TablesViewModel(ITableExchange tables, IPlatformServices platform, ILogger logger) : ObservableObject
{
    private const int MaxShownIssues = 10;

    private TableContent? _content;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Groups), nameof(IsSingle), nameof(AvailableFormats))]
    private Choice<HardwareKind?> _kind = Kinds[0];

    [ObservableProperty]
    private Choice<TableFormat> _format = Formats[0];

    [ObservableProperty]
    private bool _includesSold;

    [ObservableProperty]
    private bool _includesPersonal;

    [ObservableProperty]
    private bool _withPhotos = true;

    [ObservableProperty]
    private string? _exportMessage;

    [ObservableProperty]
    private string? _importMessage;

    [ObservableProperty]
    private string? _question;

    /// <summary>Chaque tableau, puis tous ensemble, sans valeur.</summary>
    public static IReadOnlyList<Choice<HardwareKind?>> Kinds { get; } =
    [
        .. Enum.GetValues<HardwareKind>().Select(kind => new Choice<HardwareKind?>(kind, TableLabels.TitleOf(kind))),
        new(null, Texts.Get("Table_All")),
    ];

    public static IReadOnlyList<Choice<TableFormat>> Formats { get; } =
        [.. TableFiles.Formats.Select(format => new Choice<TableFormat>(format, TableFiles.LabelOf(format)))];

    private static readonly IReadOnlyList<Choice<TableFormat>> CombinedFormats =
        [.. Formats.Where(format => TableFiles.CombinedFormats.Contains(format.Value))];

    /// <summary>Un CSV ou un texte contient un seul tableau.</summary>
    public IReadOnlyList<Choice<TableFormat>> AvailableFormats => IsSingle ? Formats : CombinedFormats;

    /// <summary>Un seul tableau est choisi. L'import n'existe que dans ce cas.</summary>
    public bool IsSingle => Kind.Value is not null;

    /// <summary>Recharge les écrans après un import.</summary>
    public Func<Task> Reload { get; init; } = () => Task.CompletedTask;

    /// <summary>Colonnes des tableaux choisis. Le choix est gardé tant que la page est ouverte.</summary>
    public IReadOnlyList<ColumnGroup> Groups => Kind.Value is { } kind
        ? [.. _groups.Where(group => group.Kind == kind).Select(group => group with { Title = null })]
        : _groups;

    private readonly IReadOnlyList<ColumnGroup> _groups = [.. Enum.GetValues<HardwareKind>().Select(kind => new ColumnGroup(
        kind, TableLabels.TitleOf(kind), [.. TableColumns.For(kind).Select(column => new ColumnRow(column, TableLabels.ColumnLabel(column, kind)))]))];

    partial void OnKindChanging(Choice<HardwareKind?> value)
    {
        // Avant le changement de la liste des formats, qui ne contient plus forcément le format choisi.
        if (value.Value is null && !CombinedFormats.Contains(Format))
        {
            Format = CombinedFormats[0];
        }
    }

    partial void OnKindChanged(Choice<HardwareKind?> value)
    {
        CancelImport();
        ExportMessage = null;
    }

    [RelayCommand]
    private void ChooseAll() => Choose(_ => true);

    [RelayCommand]
    private void ChooseNone() => Choose(_ => false);

    [RelayCommand]
    private void ChooseWithoutPersonalData()
    {
        Choose(row => !row.IsPersonal);
        IncludesPersonal = false;
    }

    private void Choose(Func<ColumnRow, bool> isChosen)
    {
        foreach (var row in Groups.SelectMany(group => group.Rows))
        {
            row.IsChosen = isChosen(row);
        }
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        ExportMessage = null;
        var requests = Groups
            .Select(group => new TableRequest(
                group.Kind, Format.Value, [.. group.Rows.Where(row => row.IsChosen).Select(row => row.Column)], IncludesSold, TableLabels.For(group.Kind))
            {
                WithPhotos = WithPhotos,
                IncludesPersonal = IncludesPersonal,
            })
            .Where(request => request.Columns.Count > 0)
            .ToList();
        if (requests.Count == 0)
        {
            ExportMessage = Texts.Get("Table_NoColumn");
            return;
        }

        try
        {
            await using var destination = await platform.CreateFileAsync(TableFiles.NameOf($"{Kind.Label}-{DateTime.Today:yyyy-MM-dd}", Format.Value));
            if (destination is not null)
            {
                var leftOut = IsSingle
                    ? await tables.WriteAsync(destination, requests[0])
                    : await tables.WriteAllAsync(destination, Kind.Label, requests);
                ExportMessage = ExportViewModel.WithLeftOut(Texts.Get("Export_Done"), leftOut);
            }
        }
#pragma warning disable CA1031 // Un disque plein ou un dossier protégé ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            ExportMessage = Texts.Get("Export_Failed");
        }
    }

    [RelayCommand]
    private Task SaveTemplateAsync() => GuardImportAsync(async kind =>
    {
        await using var destination = await platform.CreateFileAsync($"{Texts.Get("Table_TemplateName")}-{Kind.Label}.csv");
        if (destination is not null)
        {
            await tables.WriteTemplateAsync(destination, kind, TableLabels.For(kind));
            ImportMessage = Texts.Get("Table_TemplateSaved");
        }
    });

    [RelayCommand]
    private Task ChooseFileAsync() => GuardImportAsync(async kind =>
    {
        if (await platform.PickTableAsync() is not { } file)
        {
            return;
        }

        var content = await ReadAsync(file, kind);
        if (content.Issues.Count > 0)
        {
            var more = content.Issues.Count - MaxShownIssues;
            ImportMessage = string.Join('\n',
            [
                Texts.Get("Table_HasIssues"),
                .. content.Issues.Take(MaxShownIssues).Select(issue => Describe(issue, kind)),
                .. more > 0 ? new[] { Texts.Format("Table_MoreIssues", more) } : [],
            ]);
            return;
        }

        _content = content;
        ImportMessage = content.IgnoredColumns.Count == 0
            ? null
            : Texts.Format("Table_IgnoredColumns", string.Join(", ", content.IgnoredColumns));
        Question = Texts.Format("Table_ConfirmImport", content.Rows.Count);
    });

    /// <summary>Un tableau écrit dans une autre langue du logiciel est accepté aussi.</summary>
    private async Task<TableContent> ReadAsync(AttachmentSource file, HardwareKind kind)
    {
        async Task<TableContent> ReadWithAsync(TableTexts texts)
        {
            await using var source = await file.OpenAsync();
            return await tables.ReadAsync(source, kind, texts);
        }

        try
        {
            return await ReadWithAsync(TableLabels.For(kind));
        }
        catch (TableRejectedException exception) when (exception.Problem == TableFileProblem.NoNameColumn)
        {
            foreach (var language in AppLanguage.All.Where(language => language != CultureInfo.CurrentUICulture.TwoLetterISOLanguageName))
            {
                try
                {
                    return await ReadWithAsync(AppLanguage.In(language, () => TableLabels.For(kind)));
                }
                catch (TableRejectedException other) when (other.Problem == TableFileProblem.NoNameColumn)
                {
                    // Ce n'est pas non plus cette langue.
                }
            }

            throw;
        }
    }

    [RelayCommand]
    private Task ConfirmImportAsync() => GuardImportAsync(async _ =>
    {
        if (_content is not { } content)
        {
            return;
        }

        CancelImport();
        await tables.ImportAsync(content);
        await Reload();
        ImportMessage = Texts.Format("Table_Imported", content.Rows.Count);
    });

    [RelayCommand]
    private void CancelImport()
    {
        _content = null;
        Question = null;
        ImportMessage = null;
    }

    private static string Describe(TableIssue issue, HardwareKind kind)
    {
        if (issue is { Column: { } column, Value: { } value })
        {
            var shown = value.Length > 60 ? value[..60] + "…" : value;
            return Texts.Format("Table_InvalidValue", issue.Line, TableLabels.ColumnLabel(column, kind), shown);
        }

        return Texts.Format(
            "Table_InvalidLine",
            issue.Line,
            issue.Column == TableColumn.SoldOn ? Texts.Get("Table_SaleWithoutDate") : HardwareLabels.Describe(issue.Problem!.Value));
    }

    private async Task GuardImportAsync(Func<HardwareKind, Task> action)
    {
        if (Kind.Value is not { } kind)
        {
            return;
        }

        ImportMessage = null;
        try
        {
            await action(kind);
        }
        catch (TableRejectedException exception)
        {
            LogRejection(logger, exception);
            ImportMessage = Texts.Get(exception.Problem switch
            {
                TableFileProblem.TooLarge or TableFileProblem.TooManyRows => "Table_TooLarge",
                TableFileProblem.NoRows => "Table_NoRows",
                TableFileProblem.NoNameColumn => "Table_NoNameColumn",
                TableFileProblem.RepeatedColumn => "Table_RepeatedColumn",
                _ => "Table_BrokenQuotes",
            });
        }
#pragma warning disable CA1031 // Une erreur de disque ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            ImportMessage = Texts.Get("Import_Failed");
        }
    }

    [LoggerMessage(LogLevel.Warning, "Tableau refusé")]
    private static partial void LogRejection(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Échec d'un échange de tableau")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
