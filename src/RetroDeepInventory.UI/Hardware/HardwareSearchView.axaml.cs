using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>Ligne de la liste des propositions.</summary>
public sealed record SuggestionRow(string Text, string? Label);

/// <summary>
/// Champ de recherche. Quand le texte est une requête, une liste propose les champs et les valeurs :
/// les flèches choisissent, Tab ou Entrée écrit, Échap ferme.
/// </summary>
public sealed partial class HardwareSearchView : UserControl
{
    private QueryCaret? _caret;
    private int _number;

    // Sans flèche, Entrée garde ce qui est écrit : une proposition ne doit pas changer une requête finie.
    private bool _isChosen;

    public HardwareSearchView()
    {
        InitializeComponent();
        SearchBox.AddHandler(KeyDownEvent, OnKeyBefore, RoutingStrategies.Tunnel);
        SearchBox.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBox.TextProperty || change.Property == TextBox.CaretIndexProperty)
            {
                // Le texte et le curseur changent l'un après l'autre.
                Dispatcher.UIThread.Post(() => _ = SuggestAsync());
            }
        };
        SearchBox.LostFocus += (_, _) => Close();
        SuggestionList.AddHandler(PointerReleasedEvent, (_, _) => Accept(), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private async Task SuggestAsync()
    {
        var number = ++_number;
        if (!SearchBox.IsFocused || DataContext is not HardwarePageViewModel page)
        {
            Close();
            return;
        }

        try
        {
            var found = await page.SuggestAsync(SearchBox.Text, SearchBox.CaretIndex);
            if (number != _number)
            {
                return;
            }

            var rows = (found?.Choices ?? []).Select(choice => new SuggestionRow(
                choice.Text, choice.Field is { } field ? QueryLabels.LabelOf(field, page.Kind) : null)).ToList();
            if (rows.Count == 0 || (rows.Count == 1 && rows[0].Text.Trim() == found!.Value.Caret.Typed))
            {
                Close();
                return;
            }

            _caret = found!.Value.Caret;
            _isChosen = false;
            SuggestionList.ItemsSource = rows;
            SuggestionList.SelectedIndex = 0;
            SuggestionPopup.IsOpen = true;
        }
#pragma warning disable CA1031 // Sans proposition, la requête s'écrit quand même.
        catch (Exception)
#pragma warning restore CA1031
        {
            Close();
        }
    }

    private void Close()
    {
        SuggestionPopup.IsOpen = false;
        _caret = null;
    }

    private void Accept()
    {
        var text = SearchBox.Text ?? string.Empty;
        if (_caret is { } caret && SuggestionList.SelectedItem is SuggestionRow row && caret.Start + caret.Length <= text.Length)
        {
            Close();
            SearchBox.Text = text[..caret.Start] + row.Text + text[(caret.Start + caret.Length)..];
            SearchBox.CaretIndex = caret.Start + row.Text.Length;
        }
    }

    private void OnKeyBefore(object? sender, KeyEventArgs key)
    {
        if (!SuggestionPopup.IsOpen)
        {
            return;
        }

        switch (key.Key)
        {
            case Key.Down or Key.Up:
                // La première proposition est déjà choisie : la première flèche la confirme.
                var step = !_isChosen ? 0 : key.Key == Key.Down ? 1 : -1;
                SuggestionList.SelectedIndex = Math.Clamp(SuggestionList.SelectedIndex + step, 0, SuggestionList.ItemCount - 1);
                SuggestionList.ScrollIntoView(SuggestionList.SelectedIndex);
                _isChosen = true;
                break;
            case Key.Tab:
            case Key.Enter when _isChosen:
                Accept();
                break;
            case Key.Enter or Key.Escape:
                Close();
                break;
            default:
                return;
        }

        key.Handled = true;
    }

    private void OnSavedQueriesOpened(object? sender, EventArgs opened) => (DataContext as HardwarePageViewModel)?.OpenSavedQueriesCommand.Execute(null);

    private void OnSavedQueryClick(object? sender, RoutedEventArgs click)
    {
        if ((sender as Control)?.DataContext is SavedQueryLine line && DataContext is HardwarePageViewModel page)
        {
            SavedQueriesButton.Flyout?.Hide();
            page.TryQueryCommand.Execute(line.Text);
        }
    }

    private void OnDeleteQueryClick(object? sender, RoutedEventArgs click)
    {
        if ((sender as Control)?.DataContext is SavedQueryLine line)
        {
            (DataContext as HardwarePageViewModel)?.DeleteQueryCommand.Execute(line);
        }
    }

    private void OnExampleClick(object? sender, RoutedEventArgs click)
    {
        if ((sender as Control)?.DataContext is string example && DataContext is HardwarePageViewModel page)
        {
            QueryHelpButton.Flyout?.Hide();
            page.TryQueryCommand.Execute(example);
        }
    }
}
