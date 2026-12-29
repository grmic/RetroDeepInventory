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

    /// <summary>Adresses des pages lues avant de répondre, une par ligne.</summary>
    public string? Source { get; init; }

    /// <summary>Une base importée peut contenir n'importe quel texte : seules les adresses HTTPS sont rendues.</summary>
    public IReadOnlyList<Uri> ReadSources() =>
        [.. (Source ?? string.Empty).Split('\n').Select(ParseSource).OfType<Uri>().Distinct()];

    public static Uri? ParseSource(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttps ? address : null;
}
