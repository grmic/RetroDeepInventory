namespace RetroDeepInventory.Domain.Hardware;

public enum ChatRole
{
    User = 1,
    Assistant = 2,
}

/// <summary>Conversation avec l'IA à propos d'une fiche. Elle disparaît avec sa fiche.</summary>
[PersonalData(PersonalData.Conversations)]
public sealed class Conversation
{
    public const int MaxTitleLength = 100;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid ItemId { get; init; }

    public required string Title { get; set; }

    public List<ConversationMessage> Messages { get; init; } = [];
}

[PersonalData(PersonalData.Conversations)]
public sealed class ConversationMessage
{
    public const int MaxTextLength = 100_000;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ConversationId { get; set; }

    public int Order { get; set; }

    public required ChatRole Role { get; init; }

    public required string Text { get; init; }

    /// <summary>Date et heure universelles.</summary>
    public DateTime SentAt { get; init; } = DateTime.UtcNow;

    /// <summary>Modèle qui a répondu. Vide pour l'utilisateur, et pour un refus écrit par l'application.</summary>
    public string? Model { get; init; }

    /// <summary>Adresse de l'article lu avant de répondre.</summary>
    public string? Source { get; init; }
}
