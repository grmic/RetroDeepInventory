using Avalonia.Controls;

namespace RetroDeepInventory.UI;

/// <summary>
/// Champ à suggestions. AutoCompleteBox garde le choix (« MSX ») et le début saisi (« M ») : quand une autre
/// fiche s'affiche, sa liste change, le choix se vide et « M » revient dans le champ. Le choix est donc oublié avant.
/// </summary>
public sealed class SuggestionBox : AutoCompleteBox
{
    protected override Type StyleKeyOverride => typeof(AutoCompleteBox);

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
}
