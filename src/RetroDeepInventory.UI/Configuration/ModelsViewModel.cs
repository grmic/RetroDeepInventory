using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Lookup;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Configuration;

/// <summary>Modèle proposé au téléchargement.</summary>
public sealed partial class CatalogRow(CatalogModel model, bool isRecommended) : ObservableObject
{
    private const double Gigabyte = 1_000_000_000;

    [ObservableProperty]
    private bool _isInstalled;

    public CatalogModel Model => model;

    public string Label { get; } = Texts.Format("Models_Label", model.Name, model.Size / Gigabyte, model.MinMemory);

    public bool IsRecommended => isRecommended;
}

#pragma warning disable CA1001 // DownloadAsync ferme lui-même chaque demande, à sa fin.
/// <summary>Modèles de l'IA intégrée : dossier, conseil et téléchargement.</summary>
public sealed partial class ModelsViewModel : ObservableObject
#pragma warning restore CA1001
{
    private readonly ModelLibrary _library;
    private readonly AppSettings _settings;
    private readonly IPlatformServices _platform;
    private readonly ILogger _logger;
    private CancellationTokenSource? _work;

    [ObservableProperty]
    private string _folder;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand), nameof(ChooseFolderCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string? _message;

    public ModelsViewModel(ModelLibrary library, AppSettings settings, IPlatformServices platform, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(library);
        _library = library;
        _settings = settings;
        _platform = platform;
        _logger = logger;
        _folder = library.Folder;
        var recommended = ModelLibrary.Recommend(ModelLibrary.Memory);
        Rows = [.. ModelLibrary.Catalog.Select(model => new CatalogRow(model, model == recommended))];
        Advice = recommended is null
            ? Texts.Format("Models_LowMemory", ModelLibrary.Memory)
            : Texts.Format("Models_Advice", ModelLibrary.Memory, recommended.Name);
    }

    /// <summary>Donne les modèles du dossier, et celui à choisir après un téléchargement.</summary>
    public Action<IReadOnlyList<string>, string?> Show { get; init; } = (_, _) => { };

    public IReadOnlyList<CatalogRow> Rows { get; }

    public string Advice { get; }

    public bool UsesGraphicsCard
    {
        get => _settings.UsesGraphicsCard;
        set => _settings.UsesGraphicsCard = value;
    }

    public string Placement => SettingLabels.PlacementLabel(_library.LastPlacement);

    private bool IsFree => !IsBusy;

    public void Refresh(string? chosen = null)
    {
        RefreshCard();
        var found = _library.List();
        foreach (var row in Rows)
        {
            row.IsInstalled = found.Any(name => name.Split('/')[^1] == row.Model.FileName);
        }

        Show(found, chosen);
    }

    /// <summary>Le moteur a pu charger un modèle, ou mettre la carte de côté, depuis la dernière visite.</summary>
    public void RefreshCard()
    {
        OnPropertyChanged(nameof(UsesGraphicsCard));
        OnPropertyChanged(nameof(Placement));
    }

    [RelayCommand(CanExecute = nameof(IsFree))]
    private async Task ChooseFolderAsync()
    {
        if (await _platform.PickFolderAsync() is { } folder)
        {
            _library.MoveTo(folder);
            Folder = folder;
            Message = null;
            Refresh();
        }
    }

    [RelayCommand(CanExecute = nameof(IsFree))]
    private async Task DownloadAsync(CatalogRow row)
    {
        using var work = _work = new CancellationTokenSource();
        IsBusy = true;
        Progress = 0;
        Message = Texts.Format("Models_Downloading", row.Model.Name);
        try
        {
            await _library.DownloadAsync(row.Model, new Progress<double>(percent => Progress = percent), work.Token);
            Message = Texts.Format("Models_Ready", row.Model.Name);
            Refresh(row.Model.FileName);
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            Message = Texts.Get("Models_Stopped");
        }
#pragma warning disable CA1031 // Une panne du réseau ou du disque ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(_logger, exception);
            Message = Texts.Get(exception switch
            {
                ModelException { Problem: ModelProblem.InternetClosed } => "Models_InternetClosed",
                ModelException { Problem: ModelProblem.NotEnoughSpace } => "Models_NotEnoughSpace",
                ModelException { Problem: ModelProblem.Corrupted } => "Models_Corrupted",
                ModelException => "Models_FolderUnusable",
                _ => "Models_Interrupted",
            });
        }
        finally
        {
            _work = null;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Stop() => _work?.Cancel();

    [RelayCommand]
    private Task OpenPageAsync(CatalogRow row) => _platform.OpenPageAsync(row.Model.Page);

    [LoggerMessage(LogLevel.Warning, "Échec du téléchargement d'un modèle")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
