using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Configuration;

/// <summary>Consignes données à l'IA. Le texte s'enregistre sur demande : une consigne à moitié écrite ne sert jamais.</summary>
public sealed partial class PromptsViewModel : ObservableObject
{
    private readonly AppSettings _settings;

    [ObservableProperty]
    private Choice<AiPrompt> _prompt = Prompts[0];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _text;

    /// <summary>Texte enregistré affiché en dernier. S'il diffère des réglages, le navigateur l'a changé.</summary>
    private string _known;

    public PromptsViewModel(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _text = _known = settings.PromptOf(_prompt.Value);
    }

    public static IReadOnlyList<Choice<AiPrompt>> Prompts { get; } =
        [.. Enum.GetValues<AiPrompt>().Select(prompt => new Choice<AiPrompt>(prompt, SettingLabels.PromptLabel(prompt)))];

    public string Status => SettingLabels.PromptStatus(_settings.HasOwnPrompt(Prompt.Value));

    public string Note => SettingLabels.PromptNote(Prompt.Value);

    private bool HasChanged => !string.IsNullOrWhiteSpace(Text) && Text.ReplaceLineEndings("\n").Trim() != _known;

    private bool IsOwn => _settings.HasOwnPrompt(Prompt.Value);

    /// <summary>Un texte en cours d'écriture n'est jamais remplacé.</summary>
    public void Refresh()
    {
        if (!HasChanged && _settings.PromptOf(Prompt.Value) != _known)
        {
            Show();
        }
    }

    partial void OnPromptChanged(Choice<AiPrompt> value) => Show();

    [RelayCommand(CanExecute = nameof(HasChanged))]
    private void Save()
    {
        _settings.ChangePrompt(Prompt.Value, Text);
        Show();
    }

    [RelayCommand(CanExecute = nameof(IsOwn))]
    private void Restore()
    {
        _settings.ChangePrompt(Prompt.Value, null);
        Show();
    }

    private void Show()
    {
        Text = _known = _settings.PromptOf(Prompt.Value);
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Note));
        SaveCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
    }
}
