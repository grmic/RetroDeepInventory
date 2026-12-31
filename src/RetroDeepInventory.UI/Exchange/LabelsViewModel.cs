using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Labels;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Exchange;

/// <summary>Objet qui peut recevoir une étiquette.</summary>
public sealed partial class LabelRow(TableRow row) : ObservableObject
{
    [ObservableProperty]
    private bool _isChosen;

    public TableRow Row => row;

    public string Text { get; } = string.Join(" · ", new[] { row.Cells[TableColumn.Name] as string, LabelFiles.DetailOf(row), row.IsPersonal ? Texts.Get("Hardware_Personal") : null }.Where(text => !string.IsNullOrEmpty(text)));
}

/// <summary>Étiquettes avec un code QR, dans un fichier Word ou LibreOffice.</summary>
public sealed partial class LabelsViewModel(ITableExchange tables, IPreferences preferences, AppSettings settings, IAuditLog audit, IPlatformServices platform, ILogger logger) : ObservableObject
{
    private const string AddressKey = "etiquettes.adresse";
    private const string SheetKey = "etiquettes.planche";
    private const string FormatKey = "etiquettes.format";
    private List<LabelRow> _all = [];

    [ObservableProperty]
    private string? _filter;

    [ObservableProperty]
    private Choice<LabelFormat> _format = Formats.FirstOrDefault(format => format.Value.ToString() == preferences.Find(FormatKey)) ?? Formats[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastPosition))]
    private Choice<LabelSheet> _sheet = Sheets.FirstOrDefault(sheet => sheet.Value.Key == preferences.Find(SheetKey)) ?? Sheets[0];

    [ObservableProperty]
    private decimal? _firstPosition = 1;

    [ObservableProperty]
    private string? _address;

    [ObservableProperty]
    private string? _message;

    public static IReadOnlyList<Choice<LabelFormat>> Formats { get; } =
        [.. Enum.GetValues<LabelFormat>().Select(format => new Choice<LabelFormat>(format, LabelFiles.LabelOf(format)))];

    public static IReadOnlyList<Choice<LabelSheet>> Sheets { get; } =
        [.. LabelSheet.All.Select(sheet => new Choice<LabelSheet>(sheet, LabelFiles.LabelOf(sheet)))];

    /// <summary>Objets affichés. Un objet choisi le reste quand le filtre le cache.</summary>
    public ObservableCollection<LabelRow> Rows { get; } = [];

    public int LastPosition => Sheet.Value.PerPage;

    public string Count => Texts.Format("Labels_Chosen", _all.Count(row => row.IsChosen));

    public async Task RefreshAsync()
    {
        var chosen = _all.Where(row => row.IsChosen).Select(row => row.Row.Id).ToHashSet();
        var rows = new List<LabelRow>();
        foreach (var kind in Enum.GetValues<HardwareKind>())
        {
            rows.AddRange((await tables.ListAsync(kind, HardwareFilter.Empty, includesSold: false, TableLabels.For(kind)))
                .Select(row => new LabelRow(row) { IsChosen = chosen.Contains(row.Id) }));
        }

        foreach (var row in rows)
        {
            row.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Count));
        }

        _all = rows;
        Address ??= preferences.Find(AddressKey) ?? LabelFiles.DefaultAddress(settings.ServerPort);
        Show();
    }

    /// <summary>Choisit un seul objet, depuis sa fiche.</summary>
    public async Task ChooseAsync(Guid id)
    {
        Message = null;
        Filter = null;
        await RefreshAsync();
        foreach (var row in _all)
        {
            row.IsChosen = row.Row.Id == id;
        }
    }

    partial void OnFilterChanged(string? value) => Show();

    partial void OnSheetChanged(Choice<LabelSheet> value) => FirstPosition = Math.Min(FirstPosition ?? 1, value.Value.PerPage);

    private void Show()
    {
        Rows.Clear();
        foreach (var row in _all.Where(row => string.IsNullOrWhiteSpace(Filter) || row.Text.Contains(Filter.Trim(), StringComparison.CurrentCultureIgnoreCase)))
        {
            Rows.Add(row);
        }

        OnPropertyChanged(nameof(Count));
    }

    /// <summary>Une fiche personnelle se choisit une par une.</summary>
    [RelayCommand]
    private void ChooseAll() => Choose(true, Rows.Where(row => !row.Row.IsPersonal));

    [RelayCommand]
    private void ChooseNone() => Choose(false, Rows);

    private static void Choose(bool isChosen, IEnumerable<LabelRow> rows)
    {
        foreach (var row in rows)
        {
            row.IsChosen = isChosen;
        }
    }

    [RelayCommand]
    private async Task CreateAsync()
    {
        Message = null;
        if (LabelFiles.ReadAddress(Address) is not { } server)
        {
            Message = Texts.Format("Labels_AddressInvalid", LabelFiles.DefaultAddress(settings.ServerPort));
            return;
        }

        var labels = _all.Where(row => row.IsChosen).Select(row => LabelFiles.For(row.Row, server)).ToList();
        if (labels.Count == 0)
        {
            Message = Texts.Get("Labels_None");
            return;
        }

        try
        {
            await using var destination = await platform.CreateFileAsync(LabelFiles.NameOf(Format.Value));
            if (destination is not null)
            {
                var (sheet, format, first) = (Sheet.Value, Format.Value, (int)Math.Clamp(FirstPosition ?? 1, 1, LastPosition));
                await destination.WriteAsync(await Task.Run(() => LabelDocument.Write(labels, sheet, format, first)));
                audit.Write(AuditAction.LabelsExported, null, labels.Count.ToString(CultureInfo.InvariantCulture));
                preferences.Save(AddressKey, Address!.Trim());
                preferences.Save(SheetKey, sheet.Key);
                preferences.Save(FormatKey, format.ToString());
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
    }

    [LoggerMessage(LogLevel.Error, "Échec de la création des étiquettes")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
