using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Lookup;

/// <summary>Valeur trouvée pour un champ, à accepter ou non.</summary>
public sealed partial class ProposalRow(FactField target, string label, string? current, string proposed, bool isUncertain) : ObservableObject
{
    // Une valeur déjà saisie n'est remplacée que si l'utilisateur coche la ligne. Une valeur douteuse n'est jamais cochée d'avance.
    [ObservableProperty]
    private bool _isChosen = !isUncertain && string.IsNullOrWhiteSpace(current);

    public FactField Field => target;

    public string Label => label;

    public string Proposed => proposed;

    public string? Replaces { get; } = string.IsNullOrWhiteSpace(current) ? null : Texts.Format("Fill_Replaces", current);
}

public sealed record PageChoice(WebPage Page)
{
    public override string ToString() => $"{Page.Title} ({Page.Language})";
}

/// <param name="Row">Photo à montrer, ou <see langword="null"/> pour la photo principale du moment.</param>
/// <param name="Label">Texte du choix.</param>
/// <param name="IsNone">Aucune photo ne part.</param>
public sealed record PhotoChoice(AttachmentRow? Row, string Label, bool IsNone = false)
{
    public override string ToString() => Label;
}

#pragma warning disable CA1001 // RunAsync ferme lui-même chaque recherche, à sa fin.
/// <summary>Boutons « Remplir via Internet » et « Remplir avec l'IA ». Rien n'entre dans la fiche sans accord.</summary>
public sealed partial class FillViewModel(
    HardwareKind kind, FactFinder finder, PhotoPreparer photos, AppSettings settings, IPlatformServices platform, ILogger logger) : ObservableObject
{
#pragma warning restore CA1001
    private HardwareEditorViewModel? _editor;
    private CancellationTokenSource? _work;
    private bool _isListingPages;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FillFromWebCommand), nameof(FillFromAiCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _asksForInternet;

    [ObservableProperty]
    private bool _asksForAi;

    /// <summary>Article lu. En choisir un autre relance la lecture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPage))]
    private PageChoice? _page;

    [ObservableProperty]
    private bool _hasProposals;

    /// <summary>Ouvre les réglages de l'IA.</summary>
    public Action OpenAiSettings { get; init; } = () => { };

    public ObservableCollection<PageChoice> Pages { get; } = [];

    /// <summary>Pages lues par l'IA ailleurs que dans Wikipédia.</summary>
    public ObservableCollection<Uri> Sources { get; } = [];

    public ObservableCollection<ProposalRow> Proposals { get; } = [];

    /// <summary>Photos que l'IA peut lire. Vide si l'utilisateur n'a pas activé leur envoi.</summary>
    public ObservableCollection<PhotoChoice> Photos { get; } = [];

    [ObservableProperty]
    private PhotoChoice? _photo;

    public bool HasPage => Page is not null;

    private bool CanFill => !IsBusy;

    /// <summary>Une proposition ne concerne que la fiche ouverte au moment de la demande.</summary>
    public void Follow(HardwareEditorViewModel? editor)
    {
        Close();
        _editor?.Photos.CollectionChanged -= OnPhotosChanged;
        _editor = editor;
        _editor?.Photos.CollectionChanged += OnPhotosChanged;
        Photo = null;
        RefreshPhotos();
    }

    private void OnPhotosChanged(object? sender, NotifyCollectionChangedEventArgs change) => RefreshPhotos();

    /// <summary>Le réglage ou les photos de la fiche ont pu changer.</summary>
    public void RefreshPhotos()
    {
        var chosen = Photo;
        Photos.Clear();
        if (settings.SendsPhoto && _editor is { Photos: { Count: > 0 } rows })
        {
            Photos.Add(new PhotoChoice(null, Texts.Get("Hardware_MainPhoto")));
            if (rows.Count > 1)
            {
                foreach (var row in rows)
                {
                    Photos.Add(new PhotoChoice(row, LookupLabels.PhotoName(row.Caption, row.FileName)));
                }
            }

            Photos.Add(new PhotoChoice(null, Texts.Get("Fill_NoPhoto"), IsNone: true));
        }

        Photo = Photos.FirstOrDefault(choice => choice.Row == chosen?.Row && choice.IsNone == (chosen?.IsNone ?? false)) ?? Photos.FirstOrDefault();
    }

    private Func<CancellationToken, Task<byte[]?>>? PreparePhoto(HardwareEditorViewModel editor) =>
        settings.SendsPhoto && Photo is not { IsNone: true }
        && (Photo?.Row ?? editor.Photos.FirstOrDefault(row => row.IsMain) ?? editor.Photos.FirstOrDefault()) is { } row
            ? cancellation => photos.PrepareAsync(editor.Id, row.ToDraft(), FactFinder.PhotoSide, cancellation)
            : null;

    [RelayCommand(CanExecute = nameof(CanFill))]
    private Task FillFromWebAsync()
    {
        Close();
        if (!settings.AllowsInternet)
        {
            AsksForInternet = true;
            return Task.CompletedTask;
        }

        return RunAsync("Fill_Searching", async (editor, query, cancellation) =>
        {
            var found = await finder.FromWebAsync(query, cancellation);
            cancellation.ThrowIfCancellationRequested();
            ShowPages(found);
            if (found.Sheet is null)
            {
                Message = Texts.Get(found.Pages.Count == 0 ? "Fill_NoPage" : "Fill_ChoosePage");
                return;
            }

            Show(editor, found.Sheet, null, cancellation);
        });
    }

    [RelayCommand]
    private Task AllowInternetAsync()
    {
        settings.AllowsInternet = true;
        return FillFromWebAsync();
    }

    partial void OnPageChanged(PageChoice? value)
    {
        if (value is not null && !_isListingPages)
        {
            _ = RunAsync("Fill_Searching", async (editor, query, cancellation) =>
                Show(editor, (await finder.FromPageAsync(query, [], value.Page, cancellation)).Sheet!, null, cancellation));
        }
    }

    [RelayCommand(CanExecute = nameof(CanFill))]
    private Task FillFromAiAsync()
    {
        Close();
        if (settings.Ai is not { } server)
        {
            AsksForAi = true;
            return Task.CompletedTask;
        }

        return RunAsync("Fill_Thinking", async (editor, query, cancellation) =>
        {
            var found = await finder.FromAiAsync(server, query, PreparePhoto(editor), cancellation);
            cancellation.ThrowIfCancellationRequested();
            ShowPages(found);
            foreach (var source in found.Sources)
            {
                Sources.Add(source);
            }

            Show(editor, found.Sheet!, LookupLabels.DescribeAi(found), cancellation);
        });
    }

    private void ShowPages(FactFinding found)
    {
        foreach (var page in found.Pages)
        {
            Pages.Add(new PageChoice(page));
        }

        _isListingPages = true;
        Page = Pages.FirstOrDefault(choice => choice.Page == found.Page);
        _isListingPages = false;
    }

    [RelayCommand]
    private void ShowAiSettings()
    {
        Close();
        OpenAiSettings();
    }

    [RelayCommand]
    private Task OpenPageAsync() => Page is { } page ? platform.OpenPageAsync(page.Page.Address) : Task.CompletedTask;

    [RelayCommand]
    private Task OpenSourceAsync(Uri source) => platform.OpenPageAsync(source);

    [RelayCommand]
    private void Apply()
    {
        if (_editor is { } editor)
        {
            foreach (var row in Proposals.Where(row => row.IsChosen))
            {
                FactValues.Write(editor, row.Field, row.Proposed);
            }
        }

        Close();
        Message = Texts.Get("Fill_Applied");
    }

    [RelayCommand]
    private void Close()
    {
        _work?.Cancel();
        _work = null;
        IsBusy = false;
        AsksForInternet = false;
        AsksForAi = false;
        Message = null;
        Pages.Clear();
        Page = null;
        Sources.Clear();
        Proposals.Clear();
        HasProposals = false;
    }

    private void Show(HardwareEditorViewModel editor, FactSheet sheet, string? note, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (sheet.IsUnknown)
        {
            Message = note;
            return;
        }

        foreach (var (field, value) in sheet.Facts)
        {
            var current = FactValues.Read(editor, field);
            if (!string.Equals(current?.Trim(), value, StringComparison.OrdinalIgnoreCase))
            {
                Proposals.Add(new ProposalRow(field, LookupLabels.LabelOf(field, kind), current, value, sheet.IsDoubtful(field)));
            }
        }

        HasProposals = Proposals.Count > 0;
        Message = HasProposals ? note ?? Texts.Get("Fill_Check") : Texts.Get("Fill_NothingNew");
    }

    private async Task RunAsync(string progress, Func<HardwareEditorViewModel, FactQuery, CancellationToken, Task> action)
    {
        if (_editor is not { } editor)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(editor.Name))
        {
            Message = Texts.Get("Problem_NameRequired");
            return;
        }

        _work?.Cancel();
        using var work = _work = new CancellationTokenSource();
        Proposals.Clear();
        HasProposals = false;
        IsBusy = true;
        Message = Texts.Get(progress);
        try
        {
            await action(editor, new FactQuery(kind, editor.Name.Trim(), editor.Manufacturer?.Trim())
            {
                Choices = editor.Suggestions.Choices,
                Known = FactQuery.KnownFrom(kind, field => FactValues.Read(editor, field)),
            }, work.Token);
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            // Annulé par l'utilisateur ou par l'ouverture d'une autre fiche.
        }
#pragma warning disable CA1031 // Une panne du réseau ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            if (_work == work)
            {
                Message = LookupLabels.Describe((exception as LookupException)?.Problem, progress == "Fill_Thinking");
            }
        }
        finally
        {
            if (_work == work)
            {
                _work = null;
                IsBusy = false;
            }
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec d'une recherche")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
