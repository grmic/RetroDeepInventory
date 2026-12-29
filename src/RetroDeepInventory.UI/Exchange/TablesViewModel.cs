using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Localization;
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

/// <summary>Export d'un tableau et import d'un CSV.</summary>
public sealed partial class TablesViewModel(ITableExchange tables, IPlatformServices platform, ILogger logger) : ObservableObject
{
    private const int MaxShownIssues = 10;

    private TableContent? _content;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Columns))]
    private Choice<HardwareKind> _kind = Kinds[0];

    [ObservableProperty]
    private Choice<TableFormat> _format = Formats[0];

    [ObservableProperty]
    private bool _includesSold;

    [ObservableProperty]
    private string? _exportMessage;

    [ObservableProperty]
    private string? _importMessage;

    [ObservableProperty]
    private string? _question;

    public static IReadOnlyList<Choice<HardwareKind>> Kinds { get; } =
        [.. Enum.GetValues<HardwareKind>().Select(kind => new Choice<HardwareKind>(kind, TableLabels.TitleOf(kind)))];

    public static IReadOnlyList<Choice<TableFormat>> Formats { get; } =
    [
        new(TableFormat.Excel, Texts.Get("Table_Excel")),
        new(TableFormat.OpenDocument, Texts.Get("Table_OpenDocument")),
        new(TableFormat.Csv, Texts.Get("Table_Csv")),
        new(TableFormat.Html, Texts.Get("Table_Html")),
        new(TableFormat.Text, Texts.Get("Table_Text")),
    ];

    public static string ExtensionOf(TableFormat format) => format switch
    {
        TableFormat.Excel => "xlsx",
        TableFormat.OpenDocument => "ods",
        TableFormat.Csv => "csv",
        TableFormat.Html => "html",
        TableFormat.Pdf => "pdf",
        _ => "txt",
    };

    /// <summary>Recharge les écrans après un import.</summary>
    public Func<Task> Reload { get; init; } = () => Task.CompletedTask;

    /// <summary>Colonnes du type choisi. Le choix est gardé tant que la page est ouverte.</summary>
    public IReadOnlyList<ColumnRow> Columns => _columns[Kind.Value];

    private readonly Dictionary<HardwareKind, IReadOnlyList<ColumnRow>> _columns = Kinds.ToDictionary(
        kind => kind.Value,
        kind => (IReadOnlyList<ColumnRow>)[.. TableColumns.For(kind.Value)
            .Select(column => new ColumnRow(column, TableLabels.ColumnLabel(column, kind.Value)))]);

    partial void OnKindChanged(Choice<HardwareKind> value) => CancelImport();

    [RelayCommand]
    private void ChooseAll() => Choose(_ => true);

    [RelayCommand]
    private void ChooseNone() => Choose(_ => false);

    [RelayCommand]
    private void ChooseWithoutPersonalData() => Choose(row => !row.IsPersonal);

    private void Choose(Func<ColumnRow, bool> isChosen)
    {
        foreach (var row in Columns)
        {
            row.IsChosen = isChosen(row);
        }
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        ExportMessage = null;
        var columns = Columns.Where(row => row.IsChosen).Select(row => row.Column).ToList();
        if (columns.Count == 0)
        {
            ExportMessage = Texts.Get("Table_NoColumn");
            return;
        }

        try
        {
            await using var destination = await platform.CreateFileAsync($"{Kind.Label}-{DateTime.Today:yyyy-MM-dd}.{ExtensionOf(Format.Value)}");
            if (destination is not null)
            {
                await tables.WriteAsync(
                    destination, new TableRequest(Kind.Value, Format.Value, columns, IncludesSold, TableLabels.For(Kind.Value)));
                ExportMessage = Texts.Get("Export_Done");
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
    private Task SaveTemplateAsync() => GuardImportAsync(async () =>
    {
        await using var destination = await platform.CreateFileAsync($"{Texts.Get("Table_TemplateName")}-{Kind.Label}.csv");
        if (destination is not null)
        {
            await tables.WriteTemplateAsync(destination, Kind.Value, TableLabels.For(Kind.Value));
            ImportMessage = Texts.Get("Table_TemplateSaved");
        }
    });

    [RelayCommand]
    private Task ChooseFileAsync() => GuardImportAsync(async () =>
    {
        if (await platform.PickTableAsync() is not { } file)
        {
            return;
        }

        var content = await ReadAsync(file);
        if (content.Issues.Count > 0)
        {
            var more = content.Issues.Count - MaxShownIssues;
            ImportMessage = string.Join('\n',
            [
                Texts.Get("Table_HasIssues"),
                .. content.Issues.Take(MaxShownIssues).Select(Describe),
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
    private async Task<TableContent> ReadAsync(AttachmentSource file)
    {
        async Task<TableContent> ReadWithAsync(TableTexts texts)
        {
            await using var source = await file.OpenAsync();
            return await tables.ReadAsync(source, Kind.Value, texts);
        }

        try
        {
            return await ReadWithAsync(TableLabels.For(Kind.Value));
        }
        catch (TableRejectedException exception) when (exception.Problem == TableFileProblem.NoNameColumn)
        {
            foreach (var language in AppLanguage.All.Where(language => language != CultureInfo.CurrentUICulture.TwoLetterISOLanguageName))
            {
                try
                {
                    return await ReadWithAsync(AppLanguage.In(language, () => TableLabels.For(Kind.Value)));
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
    private Task ConfirmImportAsync() => GuardImportAsync(async () =>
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

    private string Describe(TableIssue issue)
    {
        if (issue is { Column: { } column, Value: { } value })
        {
            var shown = value.Length > 60 ? value[..60] + "…" : value;
            return Texts.Format("Table_InvalidValue", issue.Line, TableLabels.ColumnLabel(column, Kind.Value), shown);
        }

        return Texts.Format(
            "Table_InvalidLine",
            issue.Line,
            issue.Column == TableColumn.SoldOn ? Texts.Get("Table_SaleWithoutDate") : HardwarePageViewModel.Describe(issue.Problem!.Value));
    }

    private async Task GuardImportAsync(Func<Task> action)
    {
        ImportMessage = null;
        try
        {
            await action();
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
