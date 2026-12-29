using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Lookup;

/// <summary>Valeur trouvée pour un champ, à accepter ou non.</summary>
public sealed partial class ProposalRow(FactField target, string label, string? current, string proposed) : ObservableObject
{
    // Une valeur déjà saisie n'est remplacée que si l'utilisateur coche la ligne.
    [ObservableProperty]
    private bool _isChosen = string.IsNullOrWhiteSpace(current);

    public FactField Field => target;

    public string Label => label;

    public string Proposed => proposed;

    public string? Replaces { get; } = string.IsNullOrWhiteSpace(current) ? null : Texts.Format("Fill_Replaces", current);
}

public sealed record PageChoice(WebPage Page)
{
    public override string ToString() => $"{Page.Title} ({Page.Language})";
}

#pragma warning disable CA1001 // RunAsync ferme lui-même chaque recherche, à sa fin.
/// <summary>Boutons « Remplir via Internet » et « Remplir avec l'IA ». Rien n'entre dans la fiche sans accord.</summary>
public sealed partial class FillViewModel(
    HardwareKind kind, IWebLookup web, IAiLookup ai, AppSettings settings, IPlatformServices platform, ILogger logger) : ObservableObject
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

    public ObservableCollection<ProposalRow> Proposals { get; } = [];

    public bool HasPage => Page is not null;

    private bool CanFill => !IsBusy;

    /// <summary>Une proposition ne concerne que la fiche ouverte au moment de la demande.</summary>
    public void Follow(HardwareEditorViewModel? editor)
    {
        Close();
        _editor = editor;
    }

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
            var pages = await web.SearchAsync(query, cancellation);
            cancellation.ThrowIfCancellationRequested();
            foreach (var page in pages)
            {
                Pages.Add(new PageChoice(page));
            }

            if (pages.Count == 0 || !pages[0].IsLikely)
            {
                Message = Texts.Get(pages.Count == 0 ? "Fill_NoPage" : "Fill_ChoosePage");
                return;
            }

            _isListingPages = true;
            Page = Pages[0];
            _isListingPages = false;
            Show(editor, await web.ReadAsync(pages[0], query, cancellation), null, cancellation);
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
                Show(editor, await web.ReadAsync(value.Page, query, cancellation), null, cancellation));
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
            var article = await FindArticleAsync(query, cancellation);
            var sheet = await ai.DescribeAsync(server, query, article, cancellation);
            Show(editor, sheet, Texts.Get(article is null ? "Fill_FromMemory" : "Fill_FromArticle"), cancellation);
        });
    }

    /// <summary>Avec un article sous les yeux, l'IA se trompe beaucoup moins. Sans Internet, elle répond de mémoire.</summary>
    private async Task<string?> FindArticleAsync(FactQuery query, CancellationToken cancellation)
    {
        if (!settings.AllowsInternet)
        {
            return null;
        }

        try
        {
            if (await web.SearchAsync(query, cancellation) is not [{ IsLikely: true } page, ..])
            {
                return null;
            }

            var text = await web.ReadTextAsync(page, cancellation);
            _isListingPages = true;
            Page = new PageChoice(page);
            _isListingPages = false;
            return text;
        }
        catch (LookupException exception)
        {
            LogFailure(logger, exception);
            return null;
        }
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
    private void Apply()
    {
        if (_editor is { } editor)
        {
            foreach (var row in Proposals.Where(row => row.IsChosen))
            {
                FactLabels.Write(editor, row.Field, row.Proposed);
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
        Proposals.Clear();
        HasProposals = false;
    }

    private void Show(HardwareEditorViewModel editor, FactSheet sheet, string? note, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        foreach (var (field, value) in sheet.Facts)
        {
            var current = FactLabels.Read(editor, field);
            if (!string.Equals(current?.Trim(), value, StringComparison.OrdinalIgnoreCase))
            {
                Proposals.Add(new ProposalRow(field, FactLabels.LabelOf(field, kind), current, value));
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
                Choices = new Dictionary<FactField, IReadOnlyList<string>>
                {
                    [FactField.Family] = editor.Suggestions.Families,
                    [FactField.Category] = editor.Suggestions.Categories,
                    [FactField.PeripheralType] = editor.Suggestions.PeripheralTypes,
                    [FactField.SoftwareType] = editor.Suggestions.SoftwareTypes,
                    [FactField.SoftwareGenre] = editor.Suggestions.SoftwareGenres,
                },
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
                Message = Texts.Get(MessageFor((exception as LookupException)?.Problem, progress == "Fill_Thinking"));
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

    internal static string MessageFor(LookupProblem? problem, bool isAi) => problem switch
    {
        LookupProblem.TooManyRequests => "Fill_TooManyRequests",
        LookupProblem.UnusableModel => "Ai_UnusableModel",
        LookupProblem.Unreachable => isAi ? "Ai_Unreachable" : "Fill_Unreachable",
        _ => isAi ? "Ai_BadAnswer" : "Fill_BadAnswer",
    };

    [LoggerMessage(LogLevel.Warning, "Échec d'une recherche")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
