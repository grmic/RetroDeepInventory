using System.Collections;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI;

/// <summary>
/// Liste déroulante où l'on peut aussi écrire. La flèche montre toutes les valeurs. Une saisie ne garde que celles
/// qui contiennent chaque mot, sans tenir compte des majuscules ni des accents.
/// AutoCompleteBox garde le choix (« MSX ») et le début saisi (« M ») : quand une autre fiche s'affiche, sa liste change,
/// le choix se vide et « M » revient dans le champ. Le choix est donc oublié avant.
/// </summary>
public sealed class SuggestionBox : AutoCompleteBox
{
    private readonly Button _arrow;
    private bool _showsAll;

    public SuggestionBox()
    {
        FilterMode = AutoCompleteFilterMode.Custom;
        TextFilter = (search, suggestion) => _showsAll || Application.SearchText.Matches(search, suggestion);
        _arrow = new Button
        {
            Content = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M 0,0 L 5,5 L 10,0"),
                StrokeThickness = 1,
                [!Shape.StrokeProperty] = this[!ForegroundProperty],
            },
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = new Thickness(10, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            IsVisible = false,
        };
        AutomationProperties.SetName(_arrow, Texts.Get("Common_ShowChoices"));
        _arrow.Click += (_, _) => ShowAll();
        InnerRightContent = _arrow;
        AddHandler(TextInputEvent, (_, _) => _showsAll = false, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKeyBefore, RoutingStrategies.Tunnel);
    }

    protected override Type StyleKeyOverride => typeof(AutoCompleteBox);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsSourceProperty)
        {
            _arrow.IsVisible = change.GetNewValue<IEnumerable?>()?.GetEnumerator().MoveNext() == true;
        }
        else if (change.Property == IsDropDownOpenProperty && !change.GetNewValue<bool>())
        {
            _showsAll = false;
        }
    }

    protected override void OnDataContextBeginUpdate()
    {
        SetCurrentValue(IsDropDownOpenProperty, false);
        if (SelectedItem is not null)
        {
            var text = Text;
            SetCurrentValue(SelectedItemProperty, null);
            SetCurrentValue(TextProperty, text);
        }

        base.OnDataContextBeginUpdate();
    }

    private void OnKeyBefore(object? sender, KeyEventArgs key)
    {
        if (key.Key is Key.Down or Key.F4 && !IsDropDownOpen && _arrow.IsVisible)
        {
            ShowAll();
            key.Handled = true;
        }
        else if (key.Key is Key.Back or Key.Delete)
        {
            _showsAll = false;
        }
    }

    private void ShowAll()
    {
        if (IsDropDownOpen)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
            return;
        }

        Focus();
        _showsAll = true;
        SetCurrentValue(IsDropDownOpenProperty, true);
    }
}
