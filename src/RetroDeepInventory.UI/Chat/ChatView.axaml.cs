using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace RetroDeepInventory.UI.Chat;

public sealed partial class ChatView : UserControl
{
    private const double NearEnd = 40;

    public ChatView()
    {
        InitializeComponent();
        QuestionBox.AddHandler(KeyDownEvent, OnQuestionKeyDown, RoutingStrategies.Tunnel);
        MessagesScroll.ScrollChanged += OnScrollChanged;
    }

    private void OnQuestionKeyDown(object? sender, KeyEventArgs key)
    {
        if (key is { Key: Key.Enter, KeyModifiers: KeyModifiers.None })
        {
            key.Handled = true;
            if (DataContext is ChatViewModel chat && chat.SendCommand.CanExecute(null))
            {
                chat.SendCommand.Execute(null);
            }
        }
    }

    /// <summary>Suit la réponse qui s'allonge, sauf si l'utilisateur est remonté pour relire.</summary>
    private void OnScrollChanged(object? sender, ScrollChangedEventArgs change)
    {
        var end = MessagesScroll.Extent.Height - change.ExtentDelta.Y;
        if (change.ExtentDelta.Y > 0 && MessagesScroll.Offset.Y + MessagesScroll.Viewport.Height >= end - NearEnd)
        {
            MessagesScroll.ScrollToEnd();
        }
    }
}
