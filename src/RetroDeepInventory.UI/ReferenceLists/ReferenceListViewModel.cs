using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.UI.Localization;

namespace RetroDeepInventory.UI.ReferenceLists;

/// <summary>Écran d'une liste modifiable : ajouter, renommer, supprimer.</summary>
public sealed partial class ReferenceListViewModel(
    IReferenceListService service, string title, string hint, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    private string? _newName;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
    private string? _editedName;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand), nameof(AskDeleteCommand), nameof(DeleteCommand))]
    private ReferenceItem? _selected;

    [ObservableProperty]
    private string? _deleteQuestion;

    [ObservableProperty]
    private string? _message;

    public string Title { get; } = title;

    public string Hint { get; } = hint;

    public ObservableCollection<ReferenceItem> Items { get; } = [];

    private bool HasSelection => Selected is not null;

    private bool CanAdd => !string.IsNullOrWhiteSpace(NewName);

    private bool CanRename => HasSelection && !string.IsNullOrWhiteSpace(EditedName) && EditedName != Selected?.Name;

    public async Task LoadAsync(Guid? selectId = null)
    {
        var items = await service.ListAsync();
        Items.Clear();
        foreach (var item in items)
        {
            Items.Add(item);
        }

        Selected = Items.FirstOrDefault(item => item.Id == selectId);
    }

    partial void OnSelectedChanged(ReferenceItem? value)
    {
        EditedName = value?.Name;
        DeleteQuestion = null;
    }

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddAsync()
    {
        var name = NewName!.Trim();
        return RunAsync(() => service.AddAsync(name), name, "List_Added", async () =>
        {
            NewName = null;
            await LoadAsync(Selected?.Id);
        });
    }

    [RelayCommand(CanExecute = nameof(CanRename))]
    private Task RenameAsync()
    {
        var id = Selected!.Id;
        var name = EditedName!.Trim();
        return RunAsync(() => service.RenameAsync(id, name), name, "List_Renamed", () => LoadAsync(id));
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void AskDelete() => DeleteQuestion = Texts.Format("List_ConfirmDelete", Selected!.Name);

    [RelayCommand]
    private void CancelDelete() => DeleteQuestion = null;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task DeleteAsync()
    {
        var item = Selected!;
        return RunAsync(() => service.DeleteAsync(item.Id), item.Name, "List_Deleted", () => LoadAsync());
    }

    private async Task RunAsync(
        Func<Task<ReferenceListOutcome>> change, string name, string successKey, Func<Task> onSuccess)
    {
        try
        {
            var outcome = await change();
            switch (outcome)
            {
                case ReferenceListOutcome.Success:
                    await onSuccess();
                    Message = Texts.Format(successKey, name);
                    break;
                case ReferenceListOutcome.InvalidName:
                    Message = Texts.Format("List_InvalidName", ReferenceEntry.MaxNameLength);
                    break;
                case ReferenceListOutcome.DuplicateName:
                    Message = Texts.Format("List_DuplicateName", name);
                    break;
                case ReferenceListOutcome.NotFound:
                    await LoadAsync();
                    Message = Texts.Get("List_NotFound");
                    break;
                case ReferenceListOutcome.InUse:
                    Message = Texts.Format("List_InUse", name);
                    break;
                default:
                    throw new InvalidOperationException($"Résultat inattendu : {outcome}");
            }
        }
#pragma warning disable CA1031 // Une erreur de disque ou de base ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Error_Storage");
        }
    }

    [LoggerMessage(LogLevel.Error, "Échec de la modification d'une liste")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
