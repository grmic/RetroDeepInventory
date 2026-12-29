using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Chat;

/// <summary>Message affiché. Le texte d'une réponse s'allonge pendant qu'elle arrive.</summary>
public sealed partial class ChatRow(bool isUser, string author) : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;

    public bool IsUser => isUser;

    public string Author => author;

    /// <summary>Pages lues avant de répondre.</summary>
    public IReadOnlyList<Uri> Sources { get; init; } = [];

    public bool HasSources => Sources.Count > 0;

    public static ChatRow From(ConversationMessage message) => new(
        message.Role == ChatRole.User,
        message.Role == ChatRole.User ? Texts.Get("Chat_You") : message.Model ?? Texts.Get("Chat_App"))
    {
        Text = message.Text,
        Sources = message.ReadSources(),
    };
}

#pragma warning disable CA1001 // SendAsync ferme lui-même chaque demande, à sa fin.
/// <summary>Conversations avec l'IA sur la fiche ouverte.</summary>
public sealed partial class ChatViewModel(
    IChatService service, AppSettings settings, IPlatformServices platform, ILogger logger) : ObservableObject
#pragma warning restore CA1001
{
    private HardwareEditorViewModel? _editor;
    private CancellationTokenSource? _work;
    private bool _isListing;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConversation))]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand), nameof(AskDeleteCommand))]
    private ConversationSummary? _selected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string? _input;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(StartNewCommand), nameof(RenameCommand), nameof(AskDeleteCommand))]
    [NotifyPropertyChangedFor(nameof(CanChoose))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _needsModel;

    [ObservableProperty]
    private bool _isAskingToDelete;

    [ObservableProperty]
    private string? _newTitle;

    [ObservableProperty]
    private bool _allowsInternet;

    [ObservableProperty]
    private bool _readsWikipedia = true;

    /// <summary>Une clé de recherche est enregistrée.</summary>
    [ObservableProperty]
    private bool _canSearchWeb;

    [ObservableProperty]
    private bool _searchesWeb = true;

    /// <summary>Ouvre les réglages de l'IA.</summary>
    public Action OpenAiSettings { get; init; } = () => { };

    public static int MaxQuestionLength => ChatRequest.MaxQuestionLength;

    public static int MaxTitleLength => Conversation.MaxTitleLength;

    public ObservableCollection<ConversationSummary> Conversations { get; } = [];

    public ObservableCollection<ChatRow> Messages { get; } = [];

    public bool HasConversation => Selected is not null;

    public bool CanChoose => !IsBusy;

    private bool CanSend => !IsBusy && !string.IsNullOrWhiteSpace(Input);

    private bool CanChange => !IsBusy && HasConversation;

    /// <summary>La même fiche relue garde sa conversation. Une autre fiche ferme le chat.</summary>
    public void Follow(HardwareEditorViewModel? editor)
    {
        var isSame = editor?.Id is { } id && id == _editor?.Id;
        _editor = editor;
        if (!isSame)
        {
            Close();
        }
    }

    [RelayCommand]
    private async Task OpenAsync()
    {
        IsOpen = true;
        Message = null;
        (AllowsInternet, CanSearchWeb) = (settings.AllowsInternet, settings.CanSearchWeb);
        NeedsModel = settings.Ai is null;
        if (_editor?.Id is not { } id)
        {
            Message = Texts.Get("Chat_SaveFirst");
            return;
        }

        await GuardAsync(async () =>
        {
            await ListAsync(id, null);
            if (Conversations.Count > 0)
            {
                Selected = Conversations[0];
            }
        });
    }

    [RelayCommand]
    private void Close()
    {
        _work?.Cancel();
        _work = null;
        IsBusy = false;
        IsOpen = false;
        Input = null;
        Conversations.Clear();
        ShowEmpty();
    }

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private void StartNew() => ShowEmpty();

    /// <summary>Ouvre une nouvelle conversation et y pose aussitôt la question.</summary>
    [RelayCommand]
    private async Task AskAboutFaultAsync(FaultRow fault)
    {
        await OpenAsync();
        ShowEmptyUnlessBlocked();
        if (string.IsNullOrWhiteSpace(fault.Problem))
        {
            Message = Texts.Get("Chat_FaultRequired");
            return;
        }

        var question = Texts.Format("Chat_FaultQuestion", fault.Problem.Trim());
        if (!string.IsNullOrWhiteSpace(fault.Attempts))
        {
            question += $"\n{Texts.Format("Chat_FaultAttempts", fault.Attempts.Trim())}";
        }

        Input = question.Length <= MaxQuestionLength ? question : question[..MaxQuestionLength];
        await SendAsync();
    }

    private void ShowEmptyUnlessBlocked()
    {
        var message = Message;
        ShowEmpty();
        Message = message;
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        if (_editor is not { Id: { } id } editor)
        {
            Message = Texts.Get("Chat_SaveFirst");
            return;
        }

        NeedsModel = settings.Ai is null;
        if (settings.Ai is not { } server || IsBusy)
        {
            return;
        }

        using var work = _work = new CancellationTokenSource();
        var question = Input!.Trim();
        var asked = new ChatRow(true, Texts.Get("Chat_You")) { Text = question };
        var answer = new ChatRow(false, server.Model);
        Messages.Add(asked);
        Input = null;
        IsAskingToDelete = false;
        IsBusy = true;
        try
        {
            var request = new ChatRequest(
                editor.ToDraft(), Selected?.Id, question, server, settings.AllowsInternet && ReadsWikipedia, Texts.Get("Chat_Refusal"), SearchesWeb);
            var result = await service.AskAsync(request, progress => Report(work, answer, progress), work.Token);
            if (_work == work)
            {
                Messages.Remove(answer);
                Messages.Add(ChatRow.From(result.Message));
                Message = result.SearchProblem is { } problem ? LookupLabels.DescribeSearch(problem) : null;
                await ListAsync(id, result.ConversationId);
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            GiveBack(work, asked, answer, null);
        }
#pragma warning disable CA1031 // Une IA arrêtée ou une base occupée ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            GiveBack(work, asked, answer, exception is LookupException problem
                ? LookupLabels.Describe(problem.Problem, isAi: true)
                : Texts.Get("Chat_StorageFailed"));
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

    private void Report(CancellationTokenSource work, ChatRow answer, ChatProgress progress)
    {
        if (_work != work)
        {
            return;
        }

        Message = Texts.Get(LookupLabels.KeyOf(progress.Step));
        if (progress.Text.Length > 0)
        {
            if (answer.Text.Length == 0)
            {
                Messages.Add(answer);
            }

            answer.Text = progress.Text;
        }
    }

    /// <summary>Rien n'est enregistré : la question revient dans la zone de saisie.</summary>
    private void GiveBack(CancellationTokenSource work, ChatRow asked, ChatRow answer, string? message)
    {
        if (_work != work)
        {
            return;
        }

        Messages.Remove(asked);
        Messages.Remove(answer);
        Input = asked.Text;
        Message = message;
    }

    /// <summary>Le début de la réponse déjà reçu est gardé.</summary>
    [RelayCommand]
    private void Stop() => _work?.Cancel();

    partial void OnSelectedChanged(ConversationSummary? value)
    {
        IsAskingToDelete = false;
        NewTitle = value?.Title;
        if (!_isListing && value is not null)
        {
            _ = GuardAsync(async () =>
            {
                var messages = await service.ReadAsync(value.Id);
                if (Selected == value)
                {
                    Messages.Clear();
                    foreach (var message in messages)
                    {
                        Messages.Add(ChatRow.From(message));
                    }
                }
            });
        }
    }

    [RelayCommand(CanExecute = nameof(CanChange))]
    private Task RenameAsync() => GuardAsync(async () =>
    {
        if (Selected is { } selected && !string.IsNullOrWhiteSpace(NewTitle) && _editor?.Id is { } id)
        {
            await service.RenameAsync(selected.Id, NewTitle);
            await ListAsync(id, selected.Id);
        }
    });

    [RelayCommand(CanExecute = nameof(CanChange))]
    private void AskDelete() => IsAskingToDelete = true;

    [RelayCommand]
    private void CancelDelete() => IsAskingToDelete = false;

    [RelayCommand]
    private Task DeleteAsync() => GuardAsync(async () =>
    {
        if (Selected is { } selected && _editor?.Id is { } id)
        {
            await service.DeleteAsync(selected.Id);
            ShowEmpty();
            await ListAsync(id, null);
        }
    });

    [RelayCommand]
    private Task OpenSourceAsync(Uri source) => platform.OpenPageAsync(source);

    [RelayCommand]
    private void ShowAiSettings() => OpenAiSettings();

    /// <summary>Un modèle a pu être choisi dans Configuration entre-temps.</summary>
    public void Refresh()
    {
        NeedsModel = IsOpen && settings.Ai is null;
        (AllowsInternet, CanSearchWeb) = (settings.AllowsInternet, settings.CanSearchWeb);
    }

    private void ShowEmpty()
    {
        Selected = null;
        Messages.Clear();
        Message = null;
        IsAskingToDelete = false;
    }

    private async Task ListAsync(Guid itemId, Guid? selectId)
    {
        var found = await service.ListAsync(itemId);
        if (_editor?.Id != itemId)
        {
            return;
        }

        _isListing = true;
        Conversations.Clear();
        foreach (var conversation in found)
        {
            Conversations.Add(conversation);
        }

        Selected = Conversations.FirstOrDefault(conversation => conversation.Id == selectId);
        _isListing = false;
    }

    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // Une erreur de base ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Chat_StorageFailed");
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec d'une conversation avec l'IA")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
