using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Exchange;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>Colonne affichée dans la vue Liste.</summary>
public sealed record ListColumn(TableColumn Column, string Label, double Width);

/// <summary>Vue Liste : lignes, et colonnes choisies par l'utilisateur. Les colonnes sont gardées sur cet ordinateur.</summary>
public sealed partial class HardwareTableViewModel : ObservableObject
{
    public const double MinColumnWidth = 40;
    private const double MaxColumnWidth = 2000;

    /// <summary>Le double de la taille affichée, pour rester net sur un écran Retina.</summary>
    private const int PhotoSide = 144;

    /// <summary>Une photo de téléphone ouverte prend beaucoup de mémoire : pas trop à la fois, pour toutes les pages.</summary>
    private static readonly SemaphoreSlim PhotosAtOnce = new(3);

    private readonly HardwareKind _kind;
    private readonly ITableExchange _tables;
    private readonly IPreferences _preferences;
    private readonly Dictionary<string, Task<Bitmap?>> _photos = [];
    private int _loadNumber;
    private bool _isChoosing;

    [ObservableProperty]
    private TableRow? _selected;

    [ObservableProperty]
    private IReadOnlyList<ListColumn> _columns;

    /// <summary>Photo principale devant les autres colonnes. Elle ne se trie pas et ne se déplace pas.</summary>
    [ObservableProperty]
    private bool _showsPhoto;

    public HardwareTableViewModel(HardwareKind kind, ITableExchange tables, IPreferences preferences)
    {
        _kind = kind;
        _tables = tables;
        _preferences = preferences;
        _columns = ReadLayout(preferences.Find(LayoutKey)) ?? DefaultLayout();
        _showsPhoto = preferences.Find(PhotoKey) == bool.TrueString;

        // Le nom reste toujours affiché : sans lui, une ligne ne dit pas de quel objet elle parle.
        Choices = [.. TableColumns.For(kind).Where(column => column != TableColumn.Name)
            .Select(column => new ColumnRow(column, TableLabels.ColumnLabel(column, kind)))];
        ShowChoices();
        foreach (var choice in Choices)
        {
            choice.PropertyChanged += (_, _) => ApplyChoice(choice);
        }
    }

    public ObservableCollection<TableRow> Rows { get; } = [];

    public IReadOnlyList<ColumnRow> Choices { get; }

    private string LayoutKey => $"colonnes.{_kind}";

    private string PhotoKey => $"photo.{_kind}";

    partial void OnShowsPhotoChanged(bool value) => _preferences.Save(PhotoKey, value.ToString());

    /// <summary>Photo principale réduite. Chaque photo n'est lue qu'une fois, quand sa ligne devient visible.</summary>
    public Task<Bitmap?> FindPhotoAsync(TableRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.MainPhoto is not { } name)
        {
            return Task.FromResult<Bitmap?>(null);
        }

        if (!_photos.TryGetValue(name, out var photo))
        {
            _photos[name] = photo = ReadPhotoAsync(row);
        }

        return photo;
    }

    /// <summary>Photo principale en grand. Elle n'est pas gardée en mémoire.</summary>
    public Task<byte[]?> ReadLargePhotoAsync(TableRow row, int maxSide) => _tables.ReadPhotoAsync(row, maxSide);

    private async Task<Bitmap?> ReadPhotoAsync(TableRow row)
    {
        await PhotosAtOnce.WaitAsync();
        try
        {
            if (await _tables.ReadPhotoAsync(row, PhotoSide) is not { } content)
            {
                return null;
            }

            using var source = new MemoryStream(content);
            return new Bitmap(source);
        }
#pragma warning disable CA1031 // Une image illisible laisse seulement sa case vide.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
        finally
        {
            PhotosAtOnce.Release();
        }
    }

    /// <param name="filter">Lignes à montrer.</param>
    /// <param name="includesSold">Montre aussi les objets vendus.</param>
    /// <param name="selectId">Ligne à choisir, ou vide pour garder la même.</param>
    public async Task LoadAsync(HardwareFilter filter, bool includesSold, Guid? selectId = null)
    {
        // Une recherche lente ne doit pas remplacer le résultat d'une plus récente.
        var number = ++_loadNumber;
        var rows = await _tables.ListAsync(_kind, filter, includesSold, TableLabels.For(_kind));
        if (number != _loadNumber)
        {
            return;
        }

        // Une liste identique reste en place : elle garde sa position.
        if (Rows.Count == rows.Count && Rows.Zip(rows).All(pair =>
            pair.First.Id == pair.Second.Id && pair.First.MainPhoto == pair.Second.MainPhoto && pair.First.Cells.Count == pair.Second.Cells.Count
            && pair.First.Cells.All(cell => pair.Second.Cells.TryGetValue(cell.Key, out var value) && Equals(cell.Value, value))))
        {
            return;
        }

        // Les photos des fiches retirées ne restent pas en mémoire.
        var shown = rows.Select(row => row.MainPhoto).ToHashSet();
        foreach (var name in _photos.Keys.Where(name => !shown.Contains(name)).ToList())
        {
            _photos.Remove(name);
        }

        var selected = selectId ?? Selected?.Id;
        Rows.Clear();
        foreach (var row in rows)
        {
            Rows.Add(row);
        }

        Selected = Rows.FirstOrDefault(row => row.Id == selected);
    }

    /// <summary>Garde l'ordre et les largeurs changés à la souris.</summary>
    public void KeepLayout(IEnumerable<(TableColumn Column, double Width)> shown)
    {
        var layout = shown.Select(item => CreateColumn(item.Column, Math.Round(item.Width))).ToList();
        if (!layout.SequenceEqual(Columns))
        {
            Columns = layout;
            SaveLayout();
        }
    }

    [RelayCommand]
    private void ResetColumns()
    {
        ShowsPhoto = false;
        Columns = DefaultLayout();
        SaveLayout();
        ShowChoices();
    }

    private void ApplyChoice(ColumnRow choice)
    {
        if (!_isChoosing)
        {
            Columns = choice.IsChosen
                ? [.. Columns, CreateColumn(choice.Column)]
                : [.. Columns.Where(column => column.Column != choice.Column)];
            SaveLayout();
        }
    }

    private void ShowChoices()
    {
        _isChoosing = true;
        foreach (var choice in Choices)
        {
            choice.IsChosen = Columns.Any(column => column.Column == choice.Column);
        }

        _isChoosing = false;
    }

    private void SaveLayout() => _preferences.Save(LayoutKey, string.Join(
        ';', Columns.Select(column => string.Create(CultureInfo.InvariantCulture, $"{column.Column}={column.Width}"))));

    /// <summary>Lit les colonnes gardées. Une colonne inconnue ou abîmée est ignorée.</summary>
    private List<ListColumn>? ReadLayout(string? text)
    {
        var known = TableColumns.For(_kind);
        var columns = new List<ListColumn>();
        foreach (var parts in (text ?? string.Empty).Split(';').Select(item => item.Split('=')))
        {
            if (parts.Length == 2
                && Enum.TryParse<TableColumn>(parts[0], out var column)
                && known.Contains(column)
                && columns.TrueForAll(other => other.Column != column)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var width)
                && double.IsFinite(width))
            {
                columns.Add(CreateColumn(column, width));
            }
        }

        return columns.Exists(column => column.Column == TableColumn.Name) ? columns : null;
    }

    private List<ListColumn> DefaultLayout() => [.. TableColumns.Usual(_kind).Select(column => CreateColumn(column))];

    private ListColumn CreateColumn(TableColumn column, double? width = null) => new(
        column,
        TableLabels.ColumnLabel(column, _kind),
        Math.Clamp(width ?? DefaultWidth(column), MinColumnWidth, MaxColumnWidth));

    private static double DefaultWidth(TableColumn column) => column switch
    {
        TableColumn.Name or TableColumn.Specs or TableColumn.Storage or TableColumn.Accessories or TableColumn.Modifications or TableColumn.Notes => 220,
        _ => 140,
    };
}
