using Avalonia.Markup.Xaml;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Localization;

/// <summary>Affiche un texte traduit dans un écran : <c>{l:Tr Common_Add}</c>.</summary>
public sealed class TrExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => Texts.Get(key);
}
